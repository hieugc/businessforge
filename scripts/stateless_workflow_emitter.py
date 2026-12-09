"""Map canonical Business IR workflows to Stateless without a second state machine."""
from pathlib import Path
from string import Template

from runtime_types import identifier, literal, pascal

STATELESS_VERSION = "5.21.0"
_TEMPLATE = (Path(__file__).resolve().parents[1] /
             "src/BusinessForge.ModelGen/templates/backend/StatelessWorkflow.cs.txt")


def emit_workflow_code(ir):
    prefix = pascal(ir["projectId"])
    template = Template(_TEMPLATE.read_text(encoding="utf-8"))
    guard_template = Template(_TEMPLATE.with_name("StatelessWorkflowGuards.cs.txt").read_text(encoding="utf-8"))
    sources, workflows, unsupported, class_names = [], [], [], set()
    for workflow in sorted(ir.get("workflows", []), key=lambda item: item["id"]):
        workflow_id = workflow["id"]
        name = pascal(workflow["name"])
        if name in class_names:
            raise ValueError("Duplicate workflow class name: " + name)
        class_names.add(name)
        transitions = workflow.get("transitions") or []
        guarded = any(item.get("guardIds") for item in transitions)
        if guarded:
            unsupported.append({"workflowId": workflow_id, "reason": "WORKFLOW_GUARD_REGISTRY_NOT_WIRED"})
        status = prefix + identifier(workflow["statusType"])
        states = sorted(workflow.get("states") or [], key=lambda item: item["id"])
        state_names = {item["id"] for item in states}
        initial = workflow.get("initialStateId")
        if not states or initial not in state_names:
            unsupported.append({"workflowId": workflow_id, "reason": "INVALID_WORKFLOW_STATES"})
            continue
        terminal_checks = [
            f'        if (currentState == {status}.{identifier(state["id"])}) '
            f'return new(false, currentState, {literal(state.get("terminalErrorCode") or "WORKFLOW_TERMINAL")});'
            for state in states if state.get("terminal")
        ]
        configuration, guard_plans = [], []
        for item in sorted(transitions, key=lambda transition: transition["id"]):
            origin, destination = item["fromStateId"], item["toStateId"]
            if origin not in state_names or destination not in state_names:
                raise ValueError("Workflow transition references unknown state: " + workflow_id)
            trigger = literal(item["triggerId"])
            if guards := item.get("guardIds"):
                transition = literal(item["id"])
                labels = literal(", ".join(guards))
                guard_args = f'() => approvedTransition == {transition}, {labels}'
                operation = (f"PermitReentryIf({trigger}, {guard_args})" if origin == destination else
                             f"PermitIf({trigger}, {status}.{identifier(destination)}, {guard_args})")
                ids = ", ".join(map(literal, guards))
                rejection = literal(item.get("errorCode") or "WORKFLOW_GUARD_REJECTED")
                guard_plans.append(
                    f"        ({status}.{identifier(origin)}, {trigger}) => new({transition}, [{ids}], {rejection}),"
                )
            else:
                operation = (f"PermitReentry({trigger})" if origin == destination else
                             f"Permit({trigger}, {status}.{identifier(destination)})")
            configuration.append(f"        machine.Configure({status}.{identifier(origin)}).{operation};")
        terminal_source = "\n".join(terminal_checks)
        guard_interface = (f"public interface I{name}Guard\n{{\n"
                           f"    ValueTask<bool> AllowsAsync({status} state, string triggerId, CancellationToken cancellationToken);\n"
                           f"}}\n") if guarded else ""
        sync_guard = ('        if (RequiredGuards(currentState, triggerId) is not null)\n'
                      '            return new(false, currentState, "WORKFLOW_GUARD_REQUIRED");') if guarded else ""
        sources.append(template.substitute(
            name=name, status=status, initial=identifier(initial), terminal_checks=terminal_source,
            guard_interface=guard_interface, sync_guard=sync_guard,
            guard_methods=guard_template.substitute(
                name=name, status=status, terminal_checks=terminal_source, guard_plans="\n".join(guard_plans),
            ).rstrip() if guarded else "",
            states="\n".join(f'        machine.Configure({status}.{identifier(state["id"])});' for state in states),
            transitions="\n".join(configuration),
        ))
        workflows.append({
            "id": workflow_id, "name": name, "className": name, "entityId": workflow["entityId"],
            "stateField": workflow["stateField"], "transitionCount": len(transitions),
        })
    return {"sources": sources, "workflows": workflows, "unsupported": unsupported}
