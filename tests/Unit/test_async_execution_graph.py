"""Async execution graph tests: bounded parallelism, deterministic results and fail-fast."""
import asyncio
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from async_execution_graph import AsyncGenerationOrchestrator
from execution_graph import AdapterRegistry


def make_step(identifier, dependencies=(), adapter="adapter"):
    return {
        "id": identifier,
        "adapterId": adapter,
        "adapterVersion": "1.0.0",
        "dependsOn": list(dependencies),
        "outputRefs": [],
        "implemented": True,
    }


class AsyncOrchestratorTests(unittest.IsolatedAsyncioTestCase):
    async def test_independent_steps_overlap_and_results_are_topologically_stable(self):
        registry = AdapterRegistry()
        active = 0
        peak = 0
        release = asyncio.Event()

        async def worker(context):
            nonlocal active, peak
            active += 1
            peak = max(peak, active)
            await release.wait()
            active -= 1
            return context["step"]["id"]

        registry.register("adapter", "1.0.0", worker)
        plan = {
            "steps": [
                make_step("z"),
                make_step("a"),
                make_step("after", ["a", "z"]),
            ],
            "outputs": [],
        }
        with tempfile.TemporaryDirectory() as tmp:
            task = asyncio.create_task(
                AsyncGenerationOrchestrator(registry, max_concurrency=2).execute(plan, tmp)
            )
            await asyncio.sleep(0)
            await asyncio.sleep(0)
            self.assertEqual(peak, 2)
            release.set()
            result = await task
        self.assertEqual([item["stepId"] for item in result], ["a", "z", "after"])
        self.assertEqual(peak, 2)

    async def test_dependent_step_receives_dependency_result(self):
        registry = AdapterRegistry()
        registry.register("adapter", "1.0.0", lambda context: "root-value")

        async def child(context):
            return context["dependencyResults"]["root"] + "-child"

        registry.register("child", "1.0.0", child)
        plan = {
            "steps": [
                make_step("root"),
                make_step("child", ["root"], "child"),
            ],
            "outputs": [],
        }
        with tempfile.TemporaryDirectory() as tmp:
            result = await AsyncGenerationOrchestrator(registry).execute(plan, tmp)
        self.assertEqual(result[1]["result"], "root-value-child")

    async def test_failure_cancels_sibling_and_prevents_dependent_step(self):
        registry = AdapterRegistry()
        called = []
        sibling_started = asyncio.Event()
        sibling_cancelled = asyncio.Event()

        async def fail(context):
            called.append("fail")
            await sibling_started.wait()
            raise RuntimeError("adapter failed")

        async def sibling(context):
            called.append("sibling")
            sibling_started.set()
            try:
                await asyncio.Event().wait()
            except asyncio.CancelledError:
                sibling_cancelled.set()
                raise

        async def should_not_run(context):
            called.append("dependent")

        registry.register("adapter", "1.0.0", fail)
        registry.register("sibling", "1.0.0", sibling)
        registry.register("dependent", "1.0.0", should_not_run)
        plan = {
            "steps": [
                make_step("first"),
                make_step("parallel", adapter="sibling"),
                make_step("later", ["first"], "dependent"),
            ],
            "outputs": [],
        }
        with tempfile.TemporaryDirectory() as tmp:
            with self.assertRaisesRegex(RuntimeError, "adapter failed"):
                await AsyncGenerationOrchestrator(registry).execute(plan, tmp)
        self.assertTrue(sibling_cancelled.is_set())
        self.assertEqual(called, ["fail", "sibling"])

    async def test_concurrency_limit_is_enforced(self):
        registry = AdapterRegistry()
        active = 0
        peak = 0

        async def worker(context):
            nonlocal active, peak
            active += 1
            peak = max(peak, active)
            await asyncio.sleep(0.01)
            active -= 1

        registry.register("adapter", "1.0.0", worker)
        plan = {"steps": [make_step(str(i)) for i in range(7)], "outputs": []}
        with tempfile.TemporaryDirectory() as tmp:
            await AsyncGenerationOrchestrator(registry, max_concurrency=2).execute(plan, tmp)
        self.assertEqual(peak, 2)

    async def test_cancellation_event_cancels_in_flight_adapters(self):
        registry = AdapterRegistry()
        started = asyncio.Event()
        adapter_cancelled = asyncio.Event()
        cancellation = asyncio.Event()

        async def worker(context):
            started.set()
            try:
                await asyncio.Event().wait()
            except asyncio.CancelledError:
                adapter_cancelled.set()
                raise

        registry.register("adapter", "1.0.0", worker)
        plan = {"steps": [make_step("one")], "outputs": []}
        with tempfile.TemporaryDirectory() as tmp:
            execution = asyncio.create_task(
                AsyncGenerationOrchestrator(registry).execute(
                    plan, tmp, cancellation_event=cancellation
                )
            )
            await started.wait()
            cancellation.set()
            with self.assertRaises(asyncio.CancelledError):
                await execution
        self.assertTrue(adapter_cancelled.is_set())

    async def test_pre_cancelled_execution_does_not_invoke_adapters(self):
        registry = AdapterRegistry()
        called = []
        registry.register("adapter", "1.0.0", lambda context: called.append(True))
        event = asyncio.Event()
        event.set()
        plan = {"steps": [make_step("one")], "outputs": []}
        with tempfile.TemporaryDirectory() as tmp:
            with self.assertRaises(asyncio.CancelledError):
                await AsyncGenerationOrchestrator(registry).execute(
                    plan, tmp, cancellation_event=event
                )
        self.assertEqual(called, [])


if __name__ == "__main__":
    unittest.main()
