"""Attach generated workflow state storage to the same planned EF context source."""
from pathlib import Path
from string import Template

from runtime_types import identifier, literal, pascal

_TEMPLATE = (Path(__file__).resolve().parents[1] /
             "src/BusinessForge.ModelGen/templates/backend/WorkflowPostgresStore.cs.txt")


def append_workflow_stores(ef_preview):
    source = ef_preview["source"]
    shapes = ef_preview.get("workflowStores") or []
    if not shapes:
        return source
    prefix = ef_preview["projectId"][0].upper() + ef_preview["projectId"][1:]
    template = Template(_TEMPLATE.read_text(encoding="utf-8"))
    source = source.replace("#nullable enable\n", "#nullable enable\nusing System;\nusing System.Collections.Generic;\n"
                            "using System.Threading;\nusing System.Threading.Tasks;\n", 1)
    stores = []
    for shape in shapes:
        name = pascal(shape["name"])
        workflow = "App.Domain.Workflows." + name
        state = identifier(shape["state"])
        if shape["guarded"]:
            guard_parameter = f",\n    IReadOnlyDictionary<string, App.Domain.Workflows.I{name}Guard> guards"
            evaluate = f"await {workflow}.TryFireAsync(before, trigger, guards, ct)"
        else:
            guard_parameter = ""
            evaluate = f"{workflow}.TryFire(before, trigger)"
        stores.append(template.substitute(
            name=name, prefix=prefix, status=prefix + identifier(shape["statusType"]),
            context=prefix + "DbContext", entity=prefix + identifier(shape["entity"]),
            key=identifier(shape["key"]), state=state, guard_parameter=guard_parameter, evaluate=evaluate,
            version_literal=literal(shape["versionProperty"]), workflow_literal=literal(shape["workflowId"]),
        ))
    return source + "".join(stores)
