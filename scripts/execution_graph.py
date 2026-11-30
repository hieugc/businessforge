"""Deterministic execution DAG, versioned adapter registry and bounded process execution."""
import heapq
import os
import shutil
import subprocess
from pathlib import Path, PurePosixPath


def topological_order(steps):
    by_id = {}
    for step in steps:
        step_id = step.get("id")
        if not isinstance(step_id, str) or not step_id:
            raise ValueError("Invalid execution step ID")
        if step_id in by_id:
            raise ValueError("Duplicate step ID: " + step_id)
        by_id[step_id] = step

    indegree = {step_id: 0 for step_id in by_id}
    outgoing = {step_id: [] for step_id in by_id}
    for step_id, step in by_id.items():
        dependencies = step.get("dependsOn") or []
        if len(set(dependencies)) != len(dependencies):
            raise ValueError("Duplicate dependency in step: " + step_id)
        for dependency in dependencies:
            if dependency not in by_id:
                raise ValueError("Missing dependency " + str(dependency) + " for step " + step_id)
            indegree[step_id] += 1
            outgoing[dependency].append(step_id)

    ready = [step_id for step_id, count in indegree.items() if count == 0]
    heapq.heapify(ready)
    ordered = []
    while ready:
        step_id = heapq.heappop(ready)
        ordered.append(by_id[step_id])
        for dependent in sorted(outgoing[step_id]):
            indegree[dependent] -= 1
            if indegree[dependent] == 0:
                heapq.heappush(ready, dependent)
    if len(ordered) != len(by_id):
        cyclic = sorted(step_id for step_id, count in indegree.items() if count)
        raise ValueError("Execution graph contains a cycle: " + ", ".join(cyclic))
    return ordered


def validate_generation_plan(plan):
    outputs = {}
    for output in plan.get("outputs", []):
        relative = output.get("relativePath")
        if not isinstance(relative, str) or "\\" in relative:
            raise ValueError("Unsafe output path")
        path = PurePosixPath(relative)
        if path.is_absolute() or not path.parts or ".." in path.parts or "." in path.parts:
            raise ValueError("Unsafe output path: " + relative)
        key = relative.casefold()
        if key in outputs:
            raise ValueError("Duplicate output path: " + relative)
        outputs[key] = relative

    ordered = topological_order(plan.get("steps", []))
    for step in ordered:
        for output in step.get("outputRefs") or []:
            if not isinstance(output, str) or output.casefold() not in outputs:
                raise ValueError("Step references undeclared output: " + str(output))
    return [step["id"] for step in ordered]


class AdapterRegistry:
    def __init__(self):
        self._adapters = {}

    def register(self, adapter_id, version, callback):
        if not adapter_id or not version or not callable(callback):
            raise ValueError("Adapter registration requires ID, version and callable")
        key = (adapter_id, version)
        if key in self._adapters:
            raise ValueError("Duplicate adapter registration: " + adapter_id + "@" + version)
        self._adapters[key] = callback

    def resolve(self, adapter_id, version):
        callback = self._adapters.get((adapter_id, version))
        if callback is None:
            raise ValueError("Unavailable adapter: " + str(adapter_id) + "@" + str(version))
        return callback


class GenerationOrchestrator:
    def __init__(self, registry):
        self.registry = registry

    def execute(self, plan, workspace):
        validate_generation_plan(plan)
        ordered = topological_order(plan.get("steps", []))
        # Resolve every adapter and check implementation flags before invoking the first one.
        callbacks = []
        for step in ordered:
            if step.get("implemented") is not True:
                raise ValueError("Unimplemented generation step: " + step["id"])
            callbacks.append(self.registry.resolve(step["adapterId"], step["adapterVersion"]))

        root = Path(workspace).resolve(strict=True)
        results = []
        for step, callback in zip(ordered, callbacks):
            context = {"workspace": root, "plan": plan, "step": step,
                       "declaredOutputs": tuple(step.get("outputRefs") or [])}
            result = callback(context)
            for relative in context["declaredOutputs"]:
                path = _safe_workspace_path(root, relative)
                if path.is_symlink() or not path.is_file():
                    raise ValueError("Adapter did not produce declared output: " + relative)
            results.append({"stepId": step["id"], "result": result})
        return results


def _safe_workspace_path(root, relative):
    if not isinstance(relative, str) or "\\" in relative:
        raise ValueError("Unsafe output path")
    path = PurePosixPath(relative)
    if path.is_absolute() or not path.parts or ".." in path.parts:
        raise ValueError("Unsafe output path")
    current = root
    for part in path.parts:
        current = current / part
        if current.is_symlink():
            raise ValueError("Symlink in output path")
    if not current.resolve().is_relative_to(root):
        raise ValueError("Output path escapes workspace")
    return current


class ProcessRunner:
    """Runs only allowlisted executables with argument arrays; never invokes a shell."""
    COMMANDS = ("dotnet", "npm", "node", "python3", "git")

    def __init__(self, max_output_bytes=2_000_000):
        self.commands = {name: shutil.which(name) for name in self.COMMANDS}
        self.max_output_bytes = max_output_bytes

    def run(self, command_id, arguments, *, cwd, workspace, timeout=600):
        executable = self.commands.get(command_id)
        if executable is None:
            raise ValueError("Command is not allowlisted or unavailable: " + str(command_id))
        root = Path(workspace).resolve(strict=True)
        working = Path(cwd).resolve(strict=True)
        if not working.is_relative_to(root):
            raise ValueError("Process working directory is outside workspace")
        if not isinstance(arguments, (list, tuple)) or any(
                not isinstance(item, str) or "\x00" in item for item in arguments):
            raise ValueError("Process arguments must be a string array without NUL")
        completed = subprocess.run(
            [executable, *arguments], cwd=working, check=False, capture_output=True,
            timeout=timeout, shell=False, env=os.environ.copy())
        if len(completed.stdout) + len(completed.stderr) > self.max_output_bytes:
            raise ValueError("Process output exceeded configured byte limit")
        return {
            "exitCode": completed.returncode,
            "stdout": completed.stdout.decode("utf-8", errors="replace"),
            "stderr": completed.stderr.decode("utf-8", errors="replace")
        }
