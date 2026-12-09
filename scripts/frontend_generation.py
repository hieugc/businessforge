"""Render the pinned React frontend and bind verified custom extensions."""
import json
import shutil
from pathlib import Path

from generation_artifacts import safe_path, write

ROOT = Path(__file__).resolve().parents[1]


def _crm_lead_create_surface(lead_spec, queries):
    """Project only the reviewed, explicitly bound Create request; the list API owns authorization."""
    path = "/api/leads"
    create = lead_spec["paths"][path]["post"]
    request = create["requestBody"]["content"]["application/json"]["schema"]
    if request != {"$ref": "#/components/schemas/LeadWrite"} or not any(
        item["path"] == path and item["entity"] == "Lead" and item["featureId"] == "CRM.LEADS.LIST"
        for item in queries
    ):
        raise ValueError("CRM Lead create UI requires the reviewed request and companion list")
    schema = lead_spec["components"]["schemas"]["LeadWrite"]
    fields = []
    for key, prop in schema["properties"].items():
        if prop["type"] not in ("string", "number") or prop.get("readOnly"):
            raise ValueError("CRM Lead create UI cannot project request property: " + key)
        fields.append({"name": key[0].upper() + key[1:], "wireName": key,
                       "required": key in schema["required"], "inputKind": prop["type"],
                       **({"choices": prop["enum"]} if "enum" in prop else {})})
    return {"path": path, "entity": "Lead", "operationId": create["operationId"], "fields": fields}


def frontend(stage, ir, project_root, queries, details=(), creates=(), updates=(), deletes=(), *, lead_crud_manifest=None, action_routes=()):
    folder = safe_path(stage, project_root)
    folder.mkdir(parents=True, exist_ok=True)
    # Reuse pinned, reviewed versions and lockfile; no network resolution until explicit verify.
    package = json.loads((ROOT / "src/BusinessForge.Studio/package.json").read_text())
    lock = json.loads((ROOT / "src/BusinessForge.Studio/package-lock.json").read_text())
    package["name"] = "generated-" + ir["projectId"]
    lock["name"] = package["name"]
    lock["packages"][""]["name"] = package["name"]
    write(stage, project_root + "/package.json", json.dumps(package, indent=2) + "\n")
    write(stage, project_root + "/package-lock.json", json.dumps(lock, indent=2) + "\n")
    shutil.copyfile(ROOT / "src/BusinessForge.Studio/tsconfig.json", folder / "tsconfig.json")
    write(stage, project_root + "/vite.config.ts",
          "import { defineConfig } from 'vite';\nimport react from '@vitejs/plugin-react';\nexport default defineConfig({plugins:[react()],server:{proxy:{'/api':'http://127.0.0.1:5071'}}});\n")
    write(stage, project_root + "/index.html",
          '<!doctype html><html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Generated application</title><div id="root"></div><script type="module" src="/src/main.tsx"></script></html>\n')
    resources = [{"id": e["stableId"], "name": e["name"], "fields": [f["name"] for f in e["fields"]]} for e in ir["entities"]]
    write(stage, project_root + "/src/generated/resources.json", json.dumps(resources, indent=2) + "\n")
    # JSON metadata is generated as TypeScript too, so no resolveJsonModule setting is necessary.
    write(stage, project_root + "/src/generated/resources.ts",
          "export const resources: readonly {id:string; name:string; fields:readonly string[]}[] = " + json.dumps(resources, ensure_ascii=True) + ";\n")
    public_queries = [{k:q[k] for k in ("featureId","name","path","fields","entity","primaryKey")} for q in queries]
    write(stage, project_root + "/src/generated/queries.ts",
          "export const queries: readonly {featureId:string;name:string;path:string;fields:readonly string[];entity:string;primaryKey:string}[] = " + json.dumps(public_queries) + ";\n")
    public_details = [{k:d[k] for k in ("featureId","name","entity","path","routeParameter","primaryKey","fields")} for d in details]
    write(stage, project_root + "/src/generated/details.ts",
          "export const details: readonly {featureId:string;name:string;entity:string;path:string;routeParameter:string;primaryKey:string;fields:readonly string[]}[] = " + json.dumps(public_details) + ";\n")
    from runtime_generation import emit_openapi_spec, emit_typescript_client
    from validated_creation import add_create_openapi
    from validated_update import add_update_openapi
    spec = add_update_openapi(add_create_openapi(emit_openapi_spec(ir, queries, details), ir, creates), ir, updates)
    from validated_deletion import add_delete_openapi
    add_delete_openapi(spec, deletes)
    ui_creates = list(creates)
    if lead_crud_manifest is not None:
        from crm_lead_crud_contract import document
        lead_spec = document(lead_crud_manifest)
        lead_create = _crm_lead_create_surface(lead_spec, queries)
        if any(item["path"] == lead_create["path"] for item in ui_creates):
            raise ValueError("Duplicate CRM Lead create UI path")
        ui_creates.append(lead_create)
        for path, methods in lead_spec["paths"].items():
            routes = spec["paths"].setdefault(path, {})
            routes.update(methods)
            for method in routes.values():
                method.pop("x-businessforge-draft-workspace-roles", None)
        for group, definitions in lead_spec["components"].items():
            existing = spec["components"].setdefault(group, {})
            for key, value in definitions.items():
                if key in existing and existing[key] != value:
                    raise ValueError("CRM Lead CRUD OpenAPI component conflicts: " + key)
                existing[key] = value
    from action_http_bindings import add_workspace_assignment_openapi
    add_workspace_assignment_openapi(spec, action_routes)
    write(stage, "reports/openapi.json", json.dumps(spec, indent=2) + "\n")
    write(stage, project_root + "/src/generated/api-client.ts", emit_typescript_client(ir, queries, details, ui_creates, updates))
    templates = ROOT / "src/BusinessForge.ModelGen/templates/frontend"
    for template in ("extensionRegistry.tsx", "extension-contracts.ts"):
        write(stage, project_root + "/src/" + template, (templates / template).read_text(encoding="utf-8"))
    slots = {q["featureId"] + ".list": "list" for q in queries}
    slots.update({d["featureId"] + ".detail": "detail" for d in details})
    if len(slots) != len(queries) + len(details):
        raise ValueError("Duplicate generated frontend extension slots")
    write(stage, project_root + "/src/generated/extension-slots.ts",
          "export const extensionSlotKinds = " + json.dumps(slots, sort_keys=True, ensure_ascii=True) + " as const;\n")
    shell = (templates / "QueryShell.tsx").read_text(encoding="utf-8")
    if ui_creates:
        write(stage, project_root + "/src/generated/creates.ts",
              "export type CreateOperation = {path:string;entity:string;fields:readonly {name:string;wireName:string;"
              "required:boolean;inputKind?:'string'|'number';choices?:readonly string[]}[]};\n"
              "export const creates: readonly CreateOperation[] = " +
              json.dumps([{"path": item["path"], "entity": item["entity"], "fields": item["fields"]}
                          for item in ui_creates], ensure_ascii=True) + ";\n")
        write(stage, project_root + "/src/CreateForm.tsx", (templates / "CreateForm.tsx").read_text(encoding="utf-8"))
        shell = shell.replace("const createPaths: readonly string[] = [];",
                              "const createPaths: readonly string[] = " + json.dumps([c["path"] for c in ui_creates]) + ";", 1)
        shell = shell.replace("type Page =", """const CreateForm = React.lazy(async () => ({default: (await import('./CreateForm')).CreateForm}));

type Page =""", 1)
        shell = shell.replace("  const [page,setPage] = useState(1);", """  const [page,setPage] = useState(1);
  const [reload, setReload] = useState(0);
  const [createdFor, setCreatedFor] = useState('');""", 1)
        shell = shell.replace("},[token,query,page,id,listBlocked]);", "},[token,query,page,id,listBlocked,reload,creating]);", 1)
        shell = shell.replace("{/* generated creation surface */}", """{token && !listBlocked && query && supportsCreate && id === undefined && (creating ?
        <section aria-label="Create record">
          <a href={resourceUrl(query.featureId)}>Back to results</a>
          {data && (data.canCreate === true ?
            <React.Suspense fallback={<p role="status">Loading form…</p>}>
              <CreateForm key={query.featureId} route={query.path} token={token} onSessionExpired={()=>setToken('')}
                onCreated={()=>{
                  setCreatedFor(query.featureId);
                  setListResult(null);
                  setPage(1);
                  setReload(n=>n+1);
                  window.location.replace(resourceUrl(query.featureId));
                }} />
            </React.Suspense> : <p role="alert">You do not have permission to create this record.</p>)}
        </section> :
        <>
          {createdFor === query.featureId && <p role="status">Created successfully.</p>}
          {data?.canCreate === true && <a href={resourceUrl(query.featureId, 'new')} onClick={()=>setCreatedFor('')}>New record</a>}
        </>)}
      """, 1)
        shell = shell.replace("restoreReturnRoute();setToken(draft.trim());", "restoreReturnRoute();setCreatedFor('');setToken(draft.trim());", 1)
        shell = shell.replace("setToken('');setListResult(null);", "setToken('');setListResult(null);setCreatedFor('');", 1)
        shell = shell.replace("Read-only business query starter. Mutations are not enabled.", "Business starter with explicitly granted creation.", 1)
    if updates:
        write(stage, project_root + "/src/EditForm.tsx", (templates / "EditForm.tsx").read_text(encoding="utf-8"))
        shell = wire_generated_edit(shell, updates)
    write(stage, project_root + "/src/main.tsx", shell)

def wire_generated_edit(shell, updates):
    descriptors = [{key: update[key] for key in ("readFeatureId", "fields")} for update in updates]
    replacements = [
        ("const editOperations: readonly EditOperation[] = [];",
         "const editOperations: readonly EditOperation[] = " + json.dumps(descriptors) + ";"),
        ("type Page =", '''const EditForm = React.lazy(async () => ({default: (await import('./EditForm')).EditForm}));

type Page ='''),
        ("  const [detailBusy,setDetailBusy] = useState(false);", '''  const [detailBusy,setDetailBusy] = useState(false);
  const [detailReload,setDetailReload] = useState(0);
  const [updatedRecord,setUpdatedRecord] = useState('');'''),
        ("},[token,id,detail,detailBlocked]);", "},[token,id,detail,detailBlocked,detailReload]);"),
        ("{/* generated edit surface */}", '''{editOperation && activeDetail && (() => {
          const {etag, canUpdate, data:row} = activeDetail;
          const editable = canUpdate && etag && /^"[a-f0-9]{64}"$/i.test(etag);
          const recordKey = detail.featureId+':'+id;
          if (!editing) return <>
            {updatedRecord === recordKey && <p role="status">Updated successfully.</p>}
            {editable && <a href={resourceUrl(query.featureId,id,true)} onClick={()=>setUpdatedRecord('')}>Edit record</a>}
          </>;
          return <>
            <a href={resourceUrl(query.featureId,id)}>Back to detail</a>
            {editable && etag ? <React.Suspense fallback={<p role="status">Loading editor…</p>}>
              <EditForm key={recordKey} fields={editOperation.fields} row={row} etag={etag} token={token}
                path={detail.path.replace('{'+detail.routeParameter+'}',encodeURIComponent(id))}
                onSessionExpired={()=>{setUpdatedRecord('');setToken('');}}
                onReload={()=>{setDetailResult(null);setDetailReload(n=>n+1);}}
                onUpdated={()=>{
                  setUpdatedRecord(recordKey);
                  setDetailResult(null);
                  setDetailReload(n=>n+1);
                  window.location.replace(resourceUrl(query.featureId,id));
                }} />
            </React.Suspense> : <p role="alert">Editing is not available for this record.</p>}
          </>;
        })()}'''),
    ]
    for marker, replacement in replacements:
        if shell.count(marker) != 1:
            raise ValueError("Unexpected generated edit template anchor: " + marker)
        shell = shell.replace(marker, replacement, 1)
    return shell.replace("setToken(draft.trim());", "setUpdatedRecord('');setToken(draft.trim());", 1)


def write_frontend_extension_bindings(stage, frontend_root, verify):
    # Inspect the staged, ownership-checked copy, never execute or rewrite the
    # previous project's custom source. A single canonical file owns bindings.
    directory = safe_path(stage, frontend_root + "/src/Custom")
    allowed = {"extensions.ts", "extensions.tsx"}
    matches = sorted(p.name for p in directory.iterdir() if p.name.casefold() in allowed) if directory.is_dir() else []
    if len(matches) > 1 or any(name not in allowed for name in matches):
        raise ValueError("Custom UI extension entrypoint must be exactly extensions.ts or extensions.tsx")
    if matches and not verify:
        raise ValueError("Custom UI extension bindings require generation with --verify")
    if matches:
        source = (
            "import { extensions } from '../Custom/extensions';\n"
            "import { defineExtensions } from '../extension-contracts';\n"
            "export const extensionBindings = defineExtensions(extensions);\n"
        )
    else:
        source = (
            "import type { ExtensionRegistry } from '../extension-contracts';\n"
            "export const extensionBindings: ExtensionRegistry = {};\n"
        )
    write(stage, frontend_root + "/src/generated/extension-bindings.ts", source)
