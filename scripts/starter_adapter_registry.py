"""AR-03 adapter registrations for the existing starter GenerationPlan executor."""

from dataclasses import dataclass
from hashlib import sha256
from pathlib import Path
from threading import Event
from typing import Any, Mapping, Protocol, TypedDict

from execution_graph import AdapterRegistry, GenerationOrchestrator, _safe_workspace_path, validate_generation_plan


class StarterStepContext(TypedDict):
    workspace: Path
    plan: Mapping[str, Any]
    step: Mapping[str, Any]
    declaredOutputs: tuple[str, ...]


class StarterAdapter(Protocol):
    def __call__(self, context: StarterStepContext, /) -> Mapping[str, Any]: ...


@dataclass(frozen=True)
class StarterAdapters:
    scaffold: StarterAdapter
    models: StarterAdapter
    database: StarterAdapter
    backend: StarterAdapter
    frontend: StarterAdapter
    inspection: StarterAdapter
    verify: StarterAdapter


def execute_starter_plan(plan, workspace, *, profile, toolchain, adapters: StarterAdapters, cancelled: Event | None = None):
    """Bind injected implementations to the selected profile and verify each adapter's declared artifacts."""
    if (plan.get("profileId"), plan.get("profileVersion")) != (profile["id"], profile["version"]):
        raise ValueError("Generation plan does not match the selected profile version")
    if plan.get("toolchainDigest") != sha256(toolchain.encode("utf-8")).hexdigest():
        raise ValueError("Generation plan does not match the pinned toolchain")
    sdk = [item.removeprefix("dotnet-sdk:") for item in toolchain.split(";") if item.startswith("dotnet-sdk:")]
    if len(sdk) != 1 or not sdk[0]:
        raise ValueError("The pinned toolchain must select exactly one .NET SDK")

    selected_steps = set(validate_generation_plan(plan))
    root = Path(workspace).resolve(strict=True)
    registrations = {
        "scaffold": ("dotnet-sdk-template", sdk[0], adapters.scaffold),
        "models": ("modelgen", "1.0.0", adapters.models),
        "database": ("ef-model-emitter", "1.0.0", adapters.database),
        "backend": ("minimal-api", "1.0.0", adapters.backend),
        "frontend": ("react", "1.0.0", adapters.frontend),
        "inspection": ("business-inspection-emitter", "1.0.0", adapters.inspection),
        "verify": ("release-verifier", "1.0.0", adapters.verify),
    }
    outputs = {item["relativePath"]: item for item in plan["outputs"]}
    if any(item.get("owner") != "Generated" for item in outputs.values()):
        raise ValueError("A starter adapter may only claim generator-owned outputs")
    for relative, output in outputs.items():
        owner = output.get("generatorId")
        if owner == "bootstrap":
            if output.get("required") and not _safe_workspace_path(root, relative).is_file():
                raise ValueError(f"Required bootstrap output is missing: {relative}")
        elif owner not in selected_steps:
            raise ValueError(f"Declared output {relative} has no selected step")
    for step in plan["steps"]:
        identity = (step.get("adapterId"), step.get("adapterVersion"))
        registration = registrations.get(step["id"])
        if registration is None or identity != registration[:2] or not callable(registration[2]):
            raise ValueError(f"Unavailable adapter {identity[0]}@{identity[1]} for step {step['id']}")
        for relative in step.get("outputRefs", ()):
            if outputs.get(relative, {}).get("generatorId") != step["id"]:
                raise ValueError(f"Step {step['id']} does not own declared output {relative}")

    registry = AdapterRegistry()
    for adapter_id, version, adapter in registrations.values():
        registry.register(adapter_id, version, _verified_adapter(adapter, outputs, cancelled))
    return GenerationOrchestrator(registry).execute(plan, root)


def _verified_adapter(adapter, outputs, cancelled):
    def execute(context: StarterStepContext):
        _check_cancelled(cancelled)
        result = adapter(context)
        _check_cancelled(cancelled)
        step_id = context["step"]["id"]
        files = []
        for relative, output in sorted(outputs.items()):
            if output.get("generatorId") != step_id:
                continue
            path = _safe_workspace_path(context["workspace"], relative)
            if not path.is_file():
                if output.get("required") or relative in context["declaredOutputs"]:
                    raise ValueError(f"Adapter did not produce declared output: {relative}")
                continue
            with path.open("rb") as source:
                digest = sha256()
                size = 0
                while block := source.read(131_072):
                    digest.update(block)
                    size += len(block)
            files.append({"relativePath": relative, "sha256": digest.hexdigest(), "sizeBytes": size})
        return {**result, "verifiedOutputs": files}
    return execute


def _check_cancelled(cancelled):
    if cancelled is not None and cancelled.is_set():
        raise InterruptedError("Generation cancelled before publication")


def verify_starter_ownership(plan, workspace, carried_custom=()):
    """Partition the published tree into predeclared output and proven carry-forward."""
    from generation_artifacts import INVENTORY_PATH, inventory, is_custom_source

    files = set(inventory(workspace)["files"])
    if (workspace / INVENTORY_PATH).is_file():
        files.add(INVENTORY_PATH)
    declared = {entry["relativePath"] for entry in plan["outputs"] if entry["owner"] == "Generated"}
    carried = set(carried_custom)
    # A generated path cannot also be carried as developer-owned, even on a
    # case-insensitive filesystem. Reject ambiguous spellings on all platforms.
    if len({path.casefold() for path in files}) != len(files):
        raise ValueError("Starter output ownership is ambiguous across path casing")
    if (not carried <= files or any(not is_custom_source(path) for path in carried)
            or {path.casefold() for path in carried} & {path.casefold() for path in declared}):
        raise ValueError("Carried custom source does not agree with the generation plan")
    unknown = files - declared - carried
    if unknown:
        raise ValueError("Undeclared starter output: " + ", ".join(sorted(unknown)))
