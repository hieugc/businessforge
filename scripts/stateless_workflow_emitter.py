"""Map canonical, unguarded Business IR workflows to Stateless without a second state machine."""
from pathlib import Path
from string import Template

from runtime_types import identifier, literal, pascal

STATELESS_VERSION = "5.21.0"
_TEMPLATE = (Path(__file__).resolve().parents[1] /
             "src/BusinessForge.ModelGen/templates/backend/StatelessWorkflow.cs.txt")


def emit_workflow_code(ir):
    prefix = pascal(ir["projectId"])
    template = Template(_TEMPLATE.read_text(encoding="utf-8"))
    sources, workflows, unsupported, class_names = [], [], [], set()
    for workflow in sorted(ir.get("workflows", []), key=lambda item: item["id"]):
        workflow_id = workflow["id"]
        name = pascal(workflow["name"])
        if name in class_names:
            raise ValueError("Duplicate workflow class name: " + name)
        class_names.add(name)
        transitions = workflow.get("transitions") or []
        if any(item.get("guardIds") for item in transitions):
            unsupported.append({"workflowId": workflow_id, "reason": "UNSUPPORTED_WORKFLOW_GUARD"})
            continue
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
        configuration = []
        for item in sorted(transitions, key=lambda transition: transition["id"]):
            origin, destination = item["fromStateId"], item["toStateId"]
            if origin not in state_names or destination not in state_names:
                raise ValueError("Workflow transition references unknown state: " + workflow_id)
            trigger = literal(item["triggerId"])
            operation = (f"PermitReentry({trigger})" if origin == destination else
                         f"Permit({trigger}, {status}.{identifier(destination)})")
            configuration.append(f"        machine.Configure({status}.{identifier(origin)}).{operation};")
        sources.append(template.substitute(
            name=name, status=status, initial=identifier(initial), terminal_checks="\n".join(terminal_checks),
            states="\n".join(f'        machine.Configure({status}.{identifier(state["id"])});' for state in states),
            transitions="\n".join(configuration),
        ))
        workflows.append({
            "id": workflow_id, "name": name, "className": name, "entityId": workflow["entityId"],
            "stateField": workflow["stateField"], "transitionCount": len(transitions),
        })
    return {"sources": sources, "workflows": workflows, "unsupported": unsupported}
