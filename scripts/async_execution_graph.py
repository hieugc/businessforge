"""Async execution for dependency graphs with bounded parallel stages.

Independent nodes in the same ready frontier may run concurrently. Results are
returned in deterministic topological order, regardless of completion order.
"""
import asyncio
import inspect
from pathlib import Path

from execution_graph import (
    _safe_workspace_path,
    topological_order,
    validate_generation_plan,
)


class AsyncGenerationOrchestrator:
    def __init__(self, registry, max_concurrency=4):
        if not isinstance(max_concurrency, int) or max_concurrency < 1:
            raise ValueError("max_concurrency must be a positive integer")
        self.registry = registry
        self.max_concurrency = max_concurrency

    async def execute(self, plan, workspace, cancellation_event=None):
        validate_generation_plan(plan)
        ordered = topological_order(plan.get("steps", []))
        by_id = {step["id"]: step for step in ordered}
        callbacks = {}
        for step in ordered:
            if step.get("implemented") is not True:
                raise ValueError("Unimplemented generation step: " + step["id"])
            callbacks[step["id"]] = self.registry.resolve(
                step["adapterId"], step["adapterVersion"]
            )

        root = Path(workspace).resolve(strict=True)
        completed = {}
        pending = set(by_id)
        semaphore = asyncio.Semaphore(self.max_concurrency)

        async def invoke(step):
            if cancellation_event is not None and cancellation_event.is_set():
                raise asyncio.CancelledError()
            async with semaphore:
                if cancellation_event is not None and cancellation_event.is_set():
                    raise asyncio.CancelledError()
                context = {
                    "workspace": root,
                    "plan": plan,
                    "step": step,
                    "declaredOutputs": tuple(step.get("outputRefs") or []),
                    "dependencyResults": {
                        dep: completed[dep]
                        for dep in step.get("dependsOn", [])
                    },
                }
                value = callbacks[step["id"]](context)
                result = await value if inspect.isawaitable(value) else value
                for relative in context["declaredOutputs"]:
                    path = _safe_workspace_path(root, relative)
                    if path.is_symlink() or not path.is_file():
                        raise ValueError(
                            "Adapter did not produce declared output: " + relative
                        )
                return result

        while pending:
            if cancellation_event is not None and cancellation_event.is_set():
                raise asyncio.CancelledError()
            ready = sorted(
                step_id for step_id in pending
                if all(dep in completed for dep in by_id[step_id].get("dependsOn", []))
            )
            if not ready:
                raise ValueError("Execution graph cannot make progress")
            tasks = {step_id: asyncio.create_task(invoke(by_id[step_id])) for step_id in ready}
            frontier = asyncio.gather(*tasks.values())
            cancellation_waiter = None
            try:
                if cancellation_event is not None:
                    cancellation_waiter = asyncio.create_task(cancellation_event.wait())
                    done, _ = await asyncio.wait(
                        {frontier, cancellation_waiter},
                        return_when=asyncio.FIRST_COMPLETED,
                    )
                    if cancellation_waiter in done and cancellation_event.is_set():
                        raise asyncio.CancelledError()
                values = await frontier
            except BaseException:
                if not frontier.done():
                    frontier.cancel()
                try:
                    await frontier
                except BaseException:
                    pass
                for task in tasks.values():
                    if not task.done():
                        task.cancel()
                await asyncio.gather(*tasks.values(), return_exceptions=True)
                raise
            finally:
                if cancellation_waiter is not None:
                    if not cancellation_waiter.done():
                        cancellation_waiter.cancel()
                    await asyncio.gather(cancellation_waiter, return_exceptions=True)
            for step_id, value in zip(tasks, values):
                completed[step_id] = value
                pending.remove(step_id)

        return [
            {"stepId": step["id"], "result": completed[step["id"]]}
            for step in ordered
        ]
