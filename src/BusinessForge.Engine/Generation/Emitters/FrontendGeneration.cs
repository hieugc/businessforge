using System.Text.Json;
using System.Text.Json.Nodes;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Renders the pinned React frontend and binds verified custom extensions.
/// Replaces scripts/frontend_generation.py.
/// </summary>
public static class FrontendGeneration
{
    public static void EmitFrontend(
        string stageDir,
        JsonObject ir,
        string projectRoot,
        string repoRoot,
        IReadOnlyList<JsonObject> queries,
        IReadOnlyList<JsonObject>? details = null,
        IReadOnlyList<JsonObject>? creates = null,
        IReadOnlyList<JsonObject>? updates = null,
        IReadOnlyList<JsonObject>? deletes = null,
        string? leadCrudManifest = null,
        IReadOnlyList<JsonObject>? actionRoutes = null)
    {
        details ??= [];
        creates ??= [];
        updates ??= [];
        deletes ??= [];
        actionRoutes ??= [];

        var folder = GenerationArtifacts.SafePath(stageDir, projectRoot);
        Directory.CreateDirectory(folder);

        var pkg = JsonNode.Parse(File.ReadAllText(Path.Combine(repoRoot, "src/BusinessForge.Studio/package.json")))!.AsObject();
        var pkgName = "generated-" + ir["projectId"]!.GetValue<string>();
        pkg["name"] = pkgName;

        var indented = new JsonSerializerOptions { WriteIndented = true };
        GenerationArtifacts.Write(stageDir, projectRoot + "/package.json", pkg.ToJsonString(indented) + "\n");
        GenerationArtifacts.Write(stageDir, projectRoot + "/pnpm-lock.yaml", File.ReadAllText(Path.Combine(repoRoot, "src/BusinessForge.Studio/pnpm-lock.yaml")));
        File.Copy(Path.Combine(repoRoot, "src/BusinessForge.Studio/tsconfig.json"), Path.Combine(folder, "tsconfig.json"), overwrite: true);
        GenerationArtifacts.Write(stageDir, projectRoot + "/vite.config.ts",
            "import { defineConfig } from 'vite';\nimport react from '@vitejs/plugin-react';\nexport default defineConfig({plugins:[react()],server:{proxy:{'/api':'http://127.0.0.1:5071'}}});\n");
        GenerationArtifacts.Write(stageDir, projectRoot + "/index.html",
            "<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"><title>Generated application</title><div id=\"root\"></div><script type=\"module\" src=\"/src/main.tsx\"></script></html>\n");

        var resources = new JsonArray((ir["entities"] as JsonArray ?? []).OfType<JsonObject>().Select(e => new JsonObject
        {
            ["id"] = e["stableId"]!.GetValue<string>(),
            ["name"] = e["name"]!.GetValue<string>(),
            ["fields"] = new JsonArray((e["fields"] as JsonArray ?? []).Select(f => JsonValue.Create(f!["name"]!.GetValue<string>())).ToArray())
        }).ToArray());
        GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/resources.json", resources.ToJsonString(indented) + "\n");
        GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/resources.ts",
            "export const resources: readonly {id:string; name:string; fields:readonly string[]}[] = " + resources.ToJsonString() + ";\n");
        EmitUiDesignArtifacts(stageDir, projectRoot, ir, indented);

        var pubQueries = new JsonArray(queries.Select(q => new JsonObject
        {
            ["featureId"] = q["featureId"]!.GetValue<string>(),
            ["name"] = q["name"]!.GetValue<string>(),
            ["path"] = q["path"]!.GetValue<string>(),
            ["fields"] = q["fields"]!.DeepClone(),
            ["entity"] = q["entity"]!.GetValue<string>(),
            ["primaryKey"] = q["primaryKey"]!.GetValue<string>()
        }).ToArray());
        GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/queries.ts",
            "export const queries: readonly {featureId:string;name:string;path:string;fields:readonly string[];entity:string;primaryKey:string}[] = " + pubQueries.ToJsonString() + ";\n");

        var pubDetails = new JsonArray(details.Select(d => new JsonObject
        {
            ["featureId"] = d["featureId"]!.GetValue<string>(),
            ["name"] = d["name"]!.GetValue<string>(),
            ["entity"] = d["entity"]!.GetValue<string>(),
            ["path"] = d["path"]!.GetValue<string>(),
            ["routeParameter"] = d["routeParameter"]!.GetValue<string>(),
            ["primaryKey"] = d["primaryKey"]!.GetValue<string>(),
            ["fields"] = d["fields"]!.DeepClone()
        }).ToArray());
        GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/details.ts",
            "export const details: readonly {featureId:string;name:string;entity:string;path:string;routeParameter:string;primaryKey:string;fields:readonly string[]}[] = " + pubDetails.ToJsonString() + ";\n");

        var spec = RuntimeApiContracts.EmitOpenApiSpec(ir, queries, details);
        ValidatedCreateEmitter.AddCreateOpenApi(spec, ir, creates);
        ValidatedUpdateDeleteEmitter.AddUpdateOpenApi(spec, ir, updates);
        ValidatedUpdateDeleteEmitter.AddDeleteOpenApi(spec, deletes);

        var uiCreates = creates.Select(c => c.DeepClone().AsObject()).ToList();
        if (leadCrudManifest is not null)
        {
            var leadSpec = CrmLeadCrudContract.Document(leadCrudManifest);
            var leadCreate = CrmLeadCreateSurface(leadSpec, queries);
            if (uiCreates.Any(i => i["path"]!.GetValue<string>() == leadCreate["path"]!.GetValue<string>()))
                throw new InvalidOperationException("Duplicate CRM Lead create UI path");
            uiCreates.Add(leadCreate);

            var pathsObj = spec["paths"]!.AsObject();
            foreach (var kv in leadSpec["paths"]!.AsObject())
            {
                if (!pathsObj.ContainsKey(kv.Key)) pathsObj[kv.Key] = new JsonObject();
                var routeObj = pathsObj[kv.Key]!.AsObject();
                foreach (var m in kv.Value!.AsObject())
                {
                    var cloned = m.Value!.DeepClone().AsObject();
                    cloned.Remove("x-businessforge-draft-workspace-roles");
                    routeObj[m.Key] = cloned;
                }
            }
            var comp = spec["components"]!.AsObject();
            foreach (var grp in leadSpec["components"]!.AsObject())
            {
                if (!comp.ContainsKey(grp.Key)) comp[grp.Key] = new JsonObject();
                var existing = comp[grp.Key]!.AsObject();
                foreach (var def in grp.Value!.AsObject())
                {
                    if (existing.ContainsKey(def.Key) && !JsonNode.DeepEquals(existing[def.Key], def.Value))
                        throw new InvalidOperationException($"CRM Lead CRUD OpenAPI component conflicts: {def.Key}");
                    existing[def.Key] = def.Value!.DeepClone();
                }
            }
        }

        ActionHttpBindings.AddWorkspaceAssignmentOpenApi(spec, actionRoutes);
        GenerationArtifacts.Write(stageDir, "reports/openapi.json", spec.ToJsonString(indented) + "\n");
        GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/api-client.ts",
            RuntimeApiContracts.EmitTypeScriptClient(ir, queries, details, uiCreates, updates));

        var templates = Path.Combine(repoRoot, "src/BusinessForge.ModelGen/templates/frontend");
        foreach (var tmpl in new[] { "extensionRegistry.tsx", "extension-contracts.ts" })
            GenerationArtifacts.Write(stageDir, projectRoot + "/src/" + tmpl, File.ReadAllText(Path.Combine(templates, tmpl)));

        var slots = new JsonObject();
        foreach (var q in queries) slots[q["featureId"]!.GetValue<string>() + ".list"] = "list";
        foreach (var d in details) slots[d["featureId"]!.GetValue<string>() + ".detail"] = "detail";
        if (slots.Count != queries.Count + details.Count)
            throw new InvalidOperationException("Duplicate generated frontend extension slots");
        GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/extension-slots.ts",
            $"export const extensionSlotKinds = {slots.ToJsonString()} as const;\n");

        var shell = File.ReadAllText(Path.Combine(templates, "QueryShell.tsx"));
        if (uiCreates.Count > 0)
        {
            var createsPayload = new JsonArray(uiCreates.Select(c => new JsonObject
            {
                ["path"] = c["path"]!.GetValue<string>(),
                ["entity"] = c["entity"]!.GetValue<string>(),
                ["fields"] = MapCreateUiFields(c["fields"]!.AsArray())
            }).ToArray());
            GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/creates.ts",
                "export type CreateOperation = {path:string;entity:string;fields:readonly {name:string;wireName:string;required:boolean;inputKind?:'string'|'number';choices?:readonly string[]}[]};\n"
                + $"export const creates: readonly CreateOperation[] = {createsPayload.ToJsonString()};\n");
            GenerationArtifacts.Write(stageDir, projectRoot + "/src/CreateForm.tsx", File.ReadAllText(Path.Combine(templates, "CreateForm.tsx")));
            var createPathsJson = new JsonArray(uiCreates.Select(c => JsonValue.Create(c["path"]!.GetValue<string>())).ToArray()).ToJsonString();
            shell = shell.Replace("const createPaths: readonly string[] = [];", $"const createPaths: readonly string[] = {createPathsJson};", StringComparison.Ordinal)
                .Replace("type Page =", "const CreateForm = React.lazy(async () => ({default: (await import('./CreateForm')).CreateForm}));\n\ntype Page =", StringComparison.Ordinal)
                .Replace("  const [page,setPage] = useState(1);", "  const [page,setPage] = useState(1);\n  const [reload, setReload] = useState(0);\n  const [createdFor, setCreatedFor] = useState('');", StringComparison.Ordinal)
                .Replace("},[token,query,page,id,listBlocked]);", "},[token,query,page,id,listBlocked,reload,creating]);", StringComparison.Ordinal)
                .Replace("{/* generated creation surface */}",
                    "{token && !listBlocked && query && supportsCreate && id === undefined && (creating ?\n        <section aria-label=\"Create record\">\n          <a href={resourceUrl(query.featureId)}>Back to results</a>\n          {data && (data.canCreate === true ?\n            <React.Suspense fallback={<p role=\"status\">Loading form…</p>}>\n              <CreateForm key={query.featureId} route={query.path} token={token} onSessionExpired={()=>setToken('')}\n                onCreated={()=>{\n                  setCreatedFor(query.featureId);\n                  setListResult(null);\n                  setPage(1);\n                  setReload(n=>n+1);\n                  window.location.replace(resourceUrl(query.featureId));\n                }} />\n            </React.Suspense> : <p role=\"alert\">You do not have permission to create this record.</p>)}\n        </section> :\n        <>\n          {createdFor === query.featureId && <p role=\"status\">Created successfully.</p>}\n          {data?.canCreate === true && <a href={resourceUrl(query.featureId, 'new')} onClick={()=>setCreatedFor('')}>New record</a>}\n        </>)}\n      ", StringComparison.Ordinal)
                .Replace("restoreReturnRoute();setToken(draft.trim());", "restoreReturnRoute();setCreatedFor('');setToken(draft.trim());", StringComparison.Ordinal)
                .Replace("setToken('');setListResult(null);", "setToken('');setListResult(null);setCreatedFor('');", StringComparison.Ordinal)
                .Replace("Read-only business query starter. Mutations are not enabled.", "Business starter with explicitly granted creation.", StringComparison.Ordinal);
        }

        if (updates.Count > 0)
        {
            GenerationArtifacts.Write(stageDir, projectRoot + "/src/EditForm.tsx", File.ReadAllText(Path.Combine(templates, "EditForm.tsx")));
            shell = WireGeneratedEdit(shell, updates);
        }
        shell = shell
            .Replace("import { resources } from './generated/resources';",
                "import './generated/uiTheme.css';\nimport { uiDesign } from './generated/uiDesign';\nimport { resources } from './generated/resources';",
                StringComparison.Ordinal)
            .Replace("const columns = query?.fields ?? [];",
                "const uiCols = (((uiDesign as {tableColumns?:readonly {entityId:string;fieldName:string;visible?:boolean}[]}).tableColumns) ?? []).filter((c) => c.entityId === query?.entity && c.visible !== false);\n  const columns = uiCols.length > 0 ? uiCols.map((c) => c.fieldName) : (query?.fields ?? []);",
                StringComparison.Ordinal)
            .Replace("<strong>Application resources</strong>",
                "<strong data-ui-preset={uiDesign.theme.preset} data-ui-density={uiDesign.theme.density}>Application resources</strong>",
                StringComparison.Ordinal)
            .Replace("<div className=\"bf-query-layout\">",
                "<div className=\"bf-query-layout\" data-ui-layout={(uiDesign.layouts as readonly {shell?:string}[])?.[0]?.shell ?? 'sidebar'}>",
                StringComparison.Ordinal)
            .Replace("<p>Read-only business query starter. Mutations are not enabled.</p>",
                "<p>Read-only business query starter. Mutations are not enabled.</p>" +
                "{uiDesign.pages.length > 0 && <div data-ui-pages={uiDesign.pages.length} style={{display:'flex',gap:8,flexWrap:'wrap',marginBottom:12}}>{uiDesign.pages.map((p: {id:string;title:string;route?:string}) => <a key={p.id} href={'#' + (p.route ?? '/')} style={{padding:'4px 10px',border:'1px solid var(--bf-generated-primary, #1d4ed8)',borderRadius:'var(--bf-generated-radius, 8px)',color:'var(--bf-generated-primary, #1d4ed8)',textDecoration:'none'}}>{p.title}</a>)}</div>}" +
                "{(uiDesign.dashboardWidgets ?? []).length > 0 && <section data-ui-widgets={uiDesign.dashboardWidgets.length} style={{display:'grid',gridTemplateColumns:'repeat(auto-fit,minmax(160px,1fr))',gap:12,marginBottom:16}}>{uiDesign.dashboardWidgets.map((w: {id:string;title:string;metricType:string;entityId:string}) => <article key={w.id} style={{background:'#fff',border:'1px solid #dfe5ee',borderRadius:'var(--bf-generated-radius, 8px)',padding:12}}><div style={{fontSize:12,color:'#526077'}}>{w.metricType} · {w.entityId}</div><strong style={{color:'var(--bf-generated-primary, #1d4ed8)'}}>{w.title}</strong></article>)}</section>}",
                StringComparison.Ordinal);
        if (IsStorefrontLayout(ir))
        {
            if (uiCreates.Count == 0)
            {
                GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/creates.ts",
                    "export type CreateOperation = {path:string;entity:string;fields:readonly {name:string;wireName:string;required:boolean;inputKind?:'string'|'number';choices?:readonly string[]}[]};\n"
                    + "export const creates: readonly CreateOperation[] = [];\n");
            }
            GenerationArtifacts.Write(stageDir, projectRoot + "/src/StorefrontShell.tsx", File.ReadAllText(Path.Combine(templates, "StorefrontShell.tsx")));
            shell = WireStorefrontShell(shell);
        }
        GenerationArtifacts.Write(stageDir, projectRoot + "/src/main.tsx", shell);
    }

    private static bool IsStorefrontLayout(JsonObject ir)
    {
        var layouts = (ir["uiDesign"] as JsonObject)?["layouts"] as JsonArray;
        var firstShell = layouts?.OfType<JsonObject>().FirstOrDefault()?["shell"]?.GetValue<string>();
        return string.Equals(firstShell, "storefront", StringComparison.OrdinalIgnoreCase);
    }

    private static string WireStorefrontShell(string shell)
    {
        return shell
            .Replace("type Page =",
                "const StorefrontShell = React.lazy(async () => ({default: (await import('./StorefrontShell')).StorefrontShell}));\n\ntype Page =",
                StringComparison.Ordinal)
            .Replace("  const [busy,setBusy] = useState(false);",
                "  const [busy,setBusy] = useState(false);\n  const [adminMode,setAdminMode] = useState(false);",
                StringComparison.Ordinal)
            .Replace("return <div className=\"bf-query-shell\">",
                "if (token && capabilityReady && !adminMode && !creating && id === undefined && !listBlocked) {\n" +
                "    return <React.Suspense fallback={<p role=\"status\">Loading storefront…</p>}>\n" +
                "      <StorefrontShell token={token} queries={visibleQueries} activeQuery={query} rows={data?.items ?? []} loading={busy} error={error}\n" +
                "        canCreate={data?.canCreate === true}\n" +
                "        onSelectQuery={(fid: string)=>{setListResult(null);setPage(1);window.location.hash=resourceUrl(fid);}}\n" +
                "        onSwitchToAdmin={()=>setAdminMode(true)}\n" +
                "        onOpenCreate={()=>{if(query){setAdminMode(true);window.location.hash=resourceUrl(query.featureId,'new');}}}\n" +
                "        onRefresh={()=>{setListResult(null);setPage(1);setCapabilityReload(n=>n+1);}}\n" +
                "        onSignOut={()=>{setToken('');setListResult(null);setCapabilities(null);}} />\n" +
                "    </React.Suspense>;\n" +
                "  }\n" +
                "  return <div className=\"bf-query-shell\">",
                StringComparison.Ordinal)
            .Replace(">Application resources</strong>",
                ">Application resources</strong> {token && <button type=\"button\" style={{marginLeft:12}} onClick={()=>setAdminMode(false)}>Xem Storefront</button>}",
                StringComparison.Ordinal);
    }

    private static void EmitUiDesignArtifacts(string stageDir, string projectRoot, JsonObject ir, JsonSerializerOptions indented)
    {
        var uiDesign = (ir["uiDesign"] as JsonObject)?.DeepClone().AsObject() ?? new JsonObject();
        foreach (var arrKey in new[] { "pages", "layouts", "formFields", "tableColumns", "dashboardWidgets", "apiBindings", "preservedSlots" })
        {
            if (uiDesign[arrKey] is null) uiDesign[arrKey] = new JsonArray();
        }
        if (uiDesign["theme"] is null)
        {
            uiDesign["theme"] = new JsonObject
            {
                ["preset"] = "Enterprise",
                ["primaryColor"] = "#1d4ed8",
                ["radiusPx"] = 8,
                ["density"] = "comfortable",
            };
        }
        GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/uiDesign.json", uiDesign.ToJsonString(indented) + "\n");
        GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/uiDesign.ts",
            $"export const uiDesign = {uiDesign.ToJsonString()} as const;\n");
        var theme = uiDesign["theme"] as JsonObject;
        var primary = theme?["primaryColor"]?.GetValue<string>() ?? "#1d4ed8";
        var radius = theme?["radiusPx"]?.GetValue<int>() ?? 8;
        var density = theme?["density"]?.GetValue<string>() ?? "comfortable";
        GenerationArtifacts.Write(stageDir, projectRoot + "/src/generated/uiTheme.css",
            $":root {{ --bf-generated-primary: {primary}; --bf-generated-radius: {radius}px; --bf-generated-density: {density}; }}\n");
    }

    private static JsonArray MapCreateUiFields(JsonArray source)
    {
        var result = new JsonArray();
        foreach (var item in source.OfType<JsonObject>())
        {
            var rawType = item["inputKind"]?.GetValue<string>() ?? item["type"]?.GetValue<string>() ?? "string";
            var inputKind = rawType is "number" or "int" or "integer" or "decimal" ? "number" : "string";
            var mapped = new JsonObject
            {
                ["name"] = item["name"]!.GetValue<string>(),
                ["wireName"] = item["wireName"]!.GetValue<string>(),
                ["required"] = item["required"]?.GetValue<bool>() ?? false,
                ["inputKind"] = inputKind
            };
            if (item["choices"] is JsonArray choices) mapped["choices"] = choices.DeepClone();
            result.Add(mapped);
        }
        return result;
    }

    private static JsonObject CrmLeadCreateSurface(JsonObject leadSpec, IReadOnlyList<JsonObject> queries)
    {
        const string path = "/api/leads";
        var create = leadSpec["paths"]![path]!["post"]!.AsObject();
        if (!queries.Any(q => q["path"]!.GetValue<string>() == path && q["entity"]!.GetValue<string>() == "Lead" && q["featureId"]!.GetValue<string>() == "CRM.LEADS.LIST"))
            throw new InvalidOperationException("CRM Lead create UI requires the reviewed request and companion list");
        var schema = leadSpec["components"]!["schemas"]!["LeadWrite"]!.AsObject();
        var reqSet = (schema["required"] as JsonArray ?? []).Select(r => r!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        var fields = new JsonArray();
        foreach (var kv in schema["properties"]!.AsObject())
        {
            var prop = kv.Value!.AsObject();
            var t = prop["type"]!.GetValue<string>();
            var f = new JsonObject
            {
                ["name"] = char.ToUpperInvariant(kv.Key[0]) + kv.Key[1..],
                ["wireName"] = kv.Key,
                ["required"] = reqSet.Contains(kv.Key),
                ["inputKind"] = t
            };
            if (prop["enum"] is JsonArray en) f["choices"] = en.DeepClone();
            fields.Add(f);
        }
        return new JsonObject
        {
            ["path"] = path,
            ["entity"] = "Lead",
            ["operationId"] = create["operationId"]!.GetValue<string>(),
            ["fields"] = fields
        };
    }

    private static string WireGeneratedEdit(string shell, IReadOnlyList<JsonObject> updates)
    {
        var desc = new JsonArray(updates.Select(u => new JsonObject
        {
            ["readFeatureId"] = u["readFeatureId"]!.GetValue<string>(),
            ["fields"] = u["fields"]!.DeepClone()
        }).ToArray());
        return shell
            .Replace("const editOperations: readonly EditOperation[] = [];", $"const editOperations: readonly EditOperation[] = {desc.ToJsonString()};", StringComparison.Ordinal)
            .Replace("type Page =", "const EditForm = React.lazy(async () => ({default: (await import('./EditForm')).EditForm}));\n\ntype Page =", StringComparison.Ordinal)
            .Replace("  const [detailBusy,setDetailBusy] = useState(false);", "  const [detailBusy,setDetailBusy] = useState(false);\n  const [detailReload,setDetailReload] = useState(0);\n  const [updatedRecord,setUpdatedRecord] = useState('');", StringComparison.Ordinal)
            .Replace("},[token,id,detail,detailBlocked]);", "},[token,id,detail,detailBlocked,detailReload]);", StringComparison.Ordinal)
            .Replace("{/* generated edit surface */}",
                "{editOperation && activeDetail && (() => {\n          const {etag, canUpdate, data:row} = activeDetail;\n          const editable = canUpdate && etag && /^\"[a-f0-9]{64}\"$/i.test(etag);\n          const recordKey = detail.featureId+':'+id;\n          if (!editing) return <>\n            {updatedRecord === recordKey && <p role=\"status\">Updated successfully.</p>}\n            {editable && <a href={resourceUrl(query.featureId,id,true)} onClick={()=>setUpdatedRecord('')}>Edit record</a>}\n          </>;\n          return <>\n            <a href={resourceUrl(query.featureId,id)}>Back to detail</a>\n            {editable && etag ? <React.Suspense fallback={<p role=\"status\">Loading editor…</p>}>\n              <EditForm key={recordKey} fields={editOperation.fields} row={row} etag={etag} token={token}\n                path={detail.path.replace('{'+detail.routeParameter+'}',encodeURIComponent(id))}\n                onSessionExpired={()=>{setUpdatedRecord('');setToken('');}}\n                onReload={()=>{setDetailResult(null);setDetailReload(n=>n+1);}}\n                onUpdated={()=>{\n                  setUpdatedRecord(recordKey);\n                  setDetailResult(null);\n                  setDetailReload(n=>n+1);\n                  window.location.replace(resourceUrl(query.featureId,id));\n                }} />\n            </React.Suspense> : <p role=\"alert\">Editing is not available for this record.</p>}\n          </>;\n        })()}", StringComparison.Ordinal)
            .Replace("setToken(draft.trim());", "setUpdatedRecord('');setToken(draft.trim());", StringComparison.Ordinal);
    }

    public static void WriteFrontendExtensionBindings(string stageDir, string frontendRoot, bool verify)
    {
        var dir = GenerationArtifacts.SafePath(stageDir, frontendRoot + "/src/Custom");
        var matches = Directory.Exists(dir)
            ? Directory.EnumerateFiles(dir).Select(Path.GetFileName)
                .Where(n => n!.Equals("extensions.ts", StringComparison.OrdinalIgnoreCase) || n.Equals("extensions.tsx", StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n, StringComparer.Ordinal).ToList()
            : [];
        if (matches.Count > 1 || matches.Any(m => m is not ("extensions.ts" or "extensions.tsx")))
            throw new InvalidOperationException("Custom UI extension entrypoint must be exactly extensions.ts or extensions.tsx");
        if (matches.Count > 0 && !verify)
            throw new InvalidOperationException("Custom UI extension bindings require generation with --verify");

        var source = matches.Count > 0
            ? "import { extensions } from '../Custom/extensions';\nimport { defineExtensions } from '../extension-contracts';\nexport const extensionBindings = defineExtensions(extensions);\n"
            : "import type { ExtensionRegistry } from '../extension-contracts';\nexport const extensionBindings: ExtensionRegistry = {};\n";
        GenerationArtifacts.Write(stageDir, frontendRoot + "/src/generated/extension-bindings.ts", source);
    }
}
