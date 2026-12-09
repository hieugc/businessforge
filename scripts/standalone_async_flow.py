"""Transfer only the compiled Flow outputs declared by the starter generation plan."""

import json

from generation_artifacts import write


def preview_standalone_flows(generator, inputs, ir, plan):
    if not ir.get("businessFlows"):
        return None
    projects = json.loads(generator(inputs, "--validate-only", "true", "--async-flow-preview", "true"))
    if not isinstance(projects, list) or len(projects) != 1:
        raise ValueError("Expected exactly one async Flow preview")
    preview = projects[0]
    if preview.get("projectId") != plan["projectId"] or preview.get("irDigest") != plan["manifestDigest"]:
        raise ValueError("Async Flow preview does not match the pinned project and IR")
    declared = {
        output["relativePath"] for output in plan["outputs"]
        if output["generatorId"] == "backend" and output["owner"] == "Generated" and output["required"]
        and (output["relativePath"].startswith("src/App.Application/Flows/")
             or output["relativePath"] == "reports/async-flows.json")
    }
    files = preview.get("files")
    if not isinstance(files, dict) or not declared or set(files) != declared or any(
            not isinstance(content, str) or not content for content in files.values()):
        raise ValueError("Async Flow preview has missing or undeclared outputs")
    return files


def write_standalone_flows(stage, files):
    for path, content in (files or {}).items():
        write(stage, path, content)
