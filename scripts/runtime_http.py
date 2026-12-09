"""Compile and emit eligible, explicitly granted generated HTTP endpoints."""
import hashlib
import json
import re
from runtime_api_contracts import RESOURCE_CAPABILITIES_OPERATION, RESOURCE_CAPABILITIES_PATH
from runtime_types import identifier, literal, pascal

def compile_queries(ir):
    entities = {e["name"]: e for e in ir["entities"]}
    queries, skipped = [], []
    routes, operations = set(), set()
    for feature in sorted(ir["features"], key=lambda f: f["id"]):
        def reject(reason):
            skipped.append({"featureId":feature["id"],"reason":reason})
        entity = entities.get(feature.get("entityId"))
        api = feature.get("api") or {}
        output = feature.get("output") or []
        if (not entity or feature.get("kind") != "query" or feature.get("implementation") != "generated"
            or feature.get("steps") != ["authorize","query"] or feature.get("input")
            or len(output) != 1 or output[0].get("typeRef") != entity["name"]
            or not output[0].get("collection") or api.get("method") != "GET"):
            reject("UNSUPPORTED_FEATURE")
            continue
        route, op = api.get("path"), api.get("operationId")
        if not re.fullmatch(r"/api(?:/[A-Za-z0-9_-]+)+", route or "") or not re.fullmatch(r"[A-Za-z][A-Za-z0-9_.-]*", op or ""):
            reject("UNSUPPORTED_ROUTE")
            continue
        workspace_roles, owner_roles = set(), set()
        for matrix in ir["permissions"]:
            for grant in matrix["grants"]:
                if grant["featureId"] != feature["id"] or grant["action"] != "List":
                    continue
                if grant["scopeKind"] == "workspace":
                    workspace_roles.add(matrix["roleId"])
                elif grant["scopeKind"] == "owner":
                    field = next((f for f in entity["fields"] if f["stableId"] == grant.get("scopeFieldId") and f["type"] == "uuid"), None)
                    if field:
                        owner_roles.add((matrix["roleId"], identifier(field["name"])))
        if not workspace_roles and not owner_roles:
            reject("NO_SUPPORTED_GRANT")
            continue
        if route.lower() in routes or op.lower() in operations:
            raise ValueError("Duplicate generated route or operation ID")
        routes.add(route.lower()); operations.add(op.lower())
        queries.append({"featureId":feature["id"],"name":feature["name"],
            "entity":identifier(entity["name"]),"primaryKey":identifier(entity["primaryKey"]),
            "path":route,"operationId":op,"workspaceRoles":sorted(workspace_roles),
            "ownerRoles":[{"role":r,"field":f} for r,f in sorted(owner_roles)],
            "fields":[identifier(f["name"]) for f in entity["fields"]]})
    return queries, skipped


def compile_details(ir, queries=()):
    """Compile only explicitly granted, single UUID-key GET queries."""
    entities = {e["name"]: e for e in ir["entities"]}
    details, skipped = [], []
    operations = {q["operationId"].lower() for q in queries}
    routes = set()
    for feature in sorted(ir["features"], key=lambda f: f["id"]):
        def reject(reason):
            skipped.append({"featureId": feature["id"], "reason": reason})
        output = feature.get("output") or []
        inputs = feature.get("input") or []
        api = feature.get("api") or {}
        entity = entities.get(feature.get("entityId"))
        if (not entity or feature.get("kind") != "query" or feature.get("implementation") != "generated"
                or feature.get("steps") != ["authorize", "query"] or api.get("method") != "GET"
                or len(output) != 1 or output[0].get("collection") or output[0].get("typeRef") != entity["name"]
                or len(inputs) != 1):
            continue
        parameter = inputs[0]
        key = next((f for f in entity["fields"] if f["name"] == entity["primaryKey"]), None)
        name = parameter.get("name")
        route, op = api.get("path"), api.get("operationId")
        match = re.fullmatch(r"(/api(?:/[A-Za-z0-9_-]+)+)/\{([A-Za-z_][A-Za-z0-9_]*)\}", route or "")
        if (not key or key["type"] != "uuid" or not key.get("required")
                or parameter.get("typeRef") != "uuid" or not parameter.get("required") or parameter.get("collection")
                or not match or match[2] != name or not re.fullmatch(r"[A-Za-z][A-Za-z0-9_.-]*", op or "")):
            reject("UNSUPPORTED_DETAIL_CONTRACT")
            continue
        workspace_roles, owner_roles = set(), set()
        for matrix in ir["permissions"]:
            for grant in matrix["grants"]:
                if grant["featureId"] != feature["id"] or grant["action"] != "Read":
                    continue
                if grant["scopeKind"] == "workspace":
                    workspace_roles.add(matrix["roleId"])
                elif grant["scopeKind"] == "owner":
                    field = next((f for f in entity["fields"]
                                  if f["stableId"] == grant.get("scopeFieldId") and f["type"] == "uuid"), None)
                    if field:
                        owner_roles.add((matrix["roleId"], identifier(field["name"])))
        if not workspace_roles and not owner_roles:
            reject("NO_SUPPORTED_READ_GRANT")
            continue
        route_key = match[1].lower()
        if route_key in routes or op.lower() in operations:
            raise ValueError("Duplicate generated detail route or operation ID")
        routes.add(route_key)
        operations.add(op.lower())
        details.append({"featureId": feature["id"], "name": feature["name"],
                        "entity": identifier(entity["name"]), "primaryKey": identifier(key["name"]),
                        "path": route, "routeParameter": name, "routePattern": match[1] + "/{" + name + ":guid}",
                        "operationId": op, "workspaceRoles": sorted(workspace_roles),
                        "ownerRoles": [{"role": r, "field": f} for r, f in sorted(owner_roles)],
                        "fields": [identifier(f["name"]) for f in entity["fields"]]})
    return details, skipped


def emit_detail_lines(prefix, details, updates=(), *, normalized_projections=False):
    lines = []
    for detail in details:
        entity = prefix + detail["entity"]
        update = next((item for item in updates if item["readFeatureId"] == detail["featureId"]), None)
        http = "HttpContext http, " if update else ""
        roles = " || ".join(f"user.IsInRole({literal(role)})" for role in detail["workspaceRoles"]) or "false"
        lines.extend([
            f'        app.MapGet({literal(detail["routePattern"])}, async Task<IResult> (ClaimsPrincipal user, {http}{prefix}DbContext db, [Microsoft.AspNetCore.Mvc.FromRoute(Name = {literal(detail["routeParameter"])})] Guid businessKey, CancellationToken ct) =>',
            "        {",
            '            if (!Guid.TryParse(user.FindFirst("workspace_id")?.Value, out var actorWorkspace) || actorWorkspace != workspaceId) return Results.Forbid();',
            f"            var query = db.Set<{entity}>().AsNoTracking();",
            f"            if (!({roles}))", "            {"])
        if detail["ownerRoles"]:
            lines.append('                if (!Guid.TryParse(user.FindFirst("sub")?.Value, out var actorId) || actorId == Guid.Empty) return Results.Forbid();')
            for i, owner in enumerate(detail["ownerRoles"]):
                lines.append(f'                var ownerRole{i} = user.IsInRole({literal(owner["role"])});')
            flags = " || ".join(f"ownerRole{i}" for i in range(len(detail["ownerRoles"])))
            filters = " || ".join(f'(ownerRole{i} && e.{owner["field"]} == actorId)' for i, owner in enumerate(detail["ownerRoles"]))
            lines.extend([f"                if (!({flags})) return Results.Forbid();",
                          f"                query = query.Where(e => {filters});"])
        else:
            lines.append("                return Results.Forbid();")
        lines.append("            }")
        if normalized_projections:
            lines.append(f'            var item = await {entity}ReadProjection.Project(query.Where(e => e.{detail["primaryKey"]} == businessKey)).SingleOrDefaultAsync(ct);')
        else:
            lines.extend([f'            var item = await query.Where(e => e.{detail["primaryKey"]} == businessKey)',
                          "                .Select(e => new { " + ", ".join("e." + f for f in detail["fields"]) + " }).SingleOrDefaultAsync(ct);"])
        lines.append("            if (item is null) return Results.NotFound();")
        if update:
            from validated_update import tag_values
            lines.append(f"            http.Response.Headers.ETag = RecordTag({tag_values(update, 'item')});")
            update_roles = " || ".join(f'user.IsInRole({literal(role)})' for role in update["workspaceRoles"])
            lines.append(f'            http.Response.Headers["X-BusinessForge-Can-Update"] = ({update_roles}) ? "true" : "false";')
        lines.extend(["            return Results.Ok(item);",
                      f'        }}).WithName({literal(detail["operationId"])}).RequireAuthorization();'])
    return lines



def list_role_predicate(query):
    return " || ".join(f"user.IsInRole({literal(role)})" for role in query["workspaceRoles"]) or "false"


def emit_resource_capabilities(queries):
    if not queries:
        return []
    revision = hashlib.sha256(json.dumps(queries, sort_keys=True).encode()).hexdigest()
    lines = [
        f'        app.MapGet({literal(RESOURCE_CAPABILITIES_PATH)}, (ClaimsPrincipal user, HttpContext http) =>',
        '        {',
        '            http.Response.Headers.CacheControl = "private, no-store";',
        '            if (!Guid.TryParse(user.FindFirst("workspace_id")?.Value, out var actorWorkspace) || actorWorkspace != workspaceId) return Results.Forbid();',
        '            var entries = new List<object>();',
    ]
    if any(query["ownerRoles"] for query in queries):
        lines.append('            var validActor = Guid.TryParse(user.FindFirst("sub")?.Value, out var actorId) && actorId != Guid.Empty;')
    for query in queries:
        workspace = list_role_predicate(query)
        owner = " || ".join(f'user.IsInRole({literal(role)})' for role in sorted({r["role"] for r in query["ownerRoles"]}))
        condition = f'({workspace}) || (validActor && ({owner}))' if owner else workspace
        lines.extend([
            f'            if ({condition}) entries.Add(new {{ featureId = {literal(query["featureId"])}, action = "List", allowed = true }});',
        ])
    lines.extend([
        f'            return Results.Ok(new {{ workspaceId, revision = {literal(revision)}, entries }});',
        f'        }}).WithName({literal(RESOURCE_CAPABILITIES_OPERATION)}).RequireAuthorization();'
    ])
    return lines


def emit_query_endpoints(ir, queries, details=(), creates=(), updates=(), deletes=(), *, normalized_projections=False, crm_lead_crud=False):
    if queries and any(item["path"].rstrip("/").lower() == RESOURCE_CAPABILITIES_PATH or
                       item["operationId"].lower() == RESOURCE_CAPABILITIES_OPERATION
                       for item in (*queries, *details, *creates, *updates, *deletes)):
        raise ValueError("Business scope uses the reserved resource capabilities route or operation ID")
    prefix = identifier(ir["projectId"])
    prefix = prefix[0].upper() + prefix[1:]
    lines = ["// <auto-generated> BusinessForge </auto-generated>",
        "using System.Security.Claims;", "using Microsoft.EntityFrameworkCore;",
        "using BusinessForge.Generated.Models;", "using BusinessForge.Generated.Persistence;",
        "namespace App.Web;", "internal static class BusinessQueryEndpoints", "{",
        "    internal static void MapBusinessQueries(this WebApplication app, Guid workspaceId)", "    {"]
    if normalized_projections:
        lines.insert(1, "using App.Application.Projections;")
    if crm_lead_crud:
        lines.insert(1, "using App.Web.Generated;")
        lines.append("        app.MapCrmLeadMutations(workspaceId);")
    lines.extend(emit_resource_capabilities(queries))
    for q in queries:
        entity = prefix + q["entity"]
        roles = list_role_predicate(q)
        lines.extend([
            f'        app.MapGet({literal(q["path"])}, async Task<IResult> (ClaimsPrincipal user, {prefix}DbContext db, int? page, int? pageSize, CancellationToken ct) =>',
            "        {",
            '            if (!Guid.TryParse(user.FindFirst("workspace_id")?.Value, out var actorWorkspace) || actorWorkspace != workspaceId) return Results.Forbid();',
            "            var pageNumber = page ?? 1;",
            "            var size = pageSize ?? 25;",
            '            if (pageNumber < 1 || pageNumber > 1000000 || size < 1 || size > 100) return Results.BadRequest(new { error = "Invalid pagination" });',
            f"            var query = db.Set<{entity}>().AsNoTracking();",
            f"            if (!({roles}))", "            {"])
        if q["ownerRoles"]:
            lines.append('                if (!Guid.TryParse(user.FindFirst("sub")?.Value, out var actorId) || actorId == Guid.Empty) return Results.Forbid();')
            for i, owner in enumerate(q["ownerRoles"]):
                lines.append(f'                var ownerRole{i} = user.IsInRole({literal(owner["role"])});')
            flags = " || ".join(f"ownerRole{i}" for i in range(len(q["ownerRoles"])))
            filters = " || ".join(f'(ownerRole{i} && e.{owner["field"]} == actorId)' for i,owner in enumerate(q["ownerRoles"]))
            lines.extend([f"                if (!({flags})) return Results.Forbid();",f"                query = query.Where(e => {filters});"])
        else:
            lines.append("                return Results.Forbid();")
        create = next((item for item in creates if item["path"] == q["path"]), None)
        capability = ", canCreate = " + " || ".join(
            f"user.IsInRole({literal(role)})" for role in create["workspaceRoles"]) if create else ""
        if crm_lead_crud and q["featureId"] == "CRM.LEADS.LIST":
            capability = ", canCreate = CrmLeadCrudEndpoints.CanCreate(user)"
        lines.extend(["            }", "            var total = await query.LongCountAsync(ct);"])
        page_slice = f'query.OrderBy(e => e.{q["primaryKey"]}).Skip((pageNumber - 1) * size).Take(size)'
        if normalized_projections:
            lines.append(f"            var items = await {entity}ReadProjection.Project({page_slice}).ToListAsync(ct);")
        else:
            lines.extend([f"            var items = await {page_slice}",
                          "                .Select(e => new { " + ", ".join("e." + f for f in q["fields"]) + " }).ToListAsync(ct);"])
        lines.extend(["            return Results.Ok(new { items, total, page = pageNumber, pageSize = size" + capability + " });",
                      f'        }}).WithName({literal(q["operationId"])}).RequireAuthorization();'])
    lines.extend(emit_detail_lines(prefix, details, updates, normalized_projections=normalized_projections))
    if creates:
        from validated_creation import emit_create_lines, emit_create_requests
        lines[1:1] = ["using System.Text.Json;", "using System.Text.Json.Serialization;", "using App.Application.Validation;"]
        lines.extend(emit_create_lines(ir, creates))
        if updates:
            from validated_update import emit_update_lines
            lines.extend(emit_update_lines(ir, updates))
        if deletes:
            from validated_deletion import emit_delete_lines
            lines.extend(emit_delete_lines(ir, deletes))
        lines.append("    }")
        if updates:
            lines.extend([
                "    private static string RecordTag(params object?[] values) =>",
                '        "\\"" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(values))) + "\\"";'
            ])
            lines.insert(1, "#nullable enable")
        lines.extend(["}"] + emit_create_requests(creates))
        return "\n".join(lines) + "\n"
    return "\n".join(lines + ["    }","}"]) + "\n"

def emit_program(project_id, has_queries, has_actions=False, *, action_startup=False, workspace_assignment=False):
    prefix = identifier(project_id)
    prefix = prefix[0].upper() + prefix[1:]
    lines = [
        "using App.Web;",
        "using App.Infrastructure.Seeding;",
        "using BusinessForge.Generated.Persistence;",
        "using Microsoft.EntityFrameworkCore;",
        "using Microsoft.Extensions.DependencyInjection;",
        "using System.Text.Json;",
        "using System.Text.Json.Serialization;",
        'var seedCommand = args.Length > 0 && args[0] == "--seed-profile";',
        'if (seedCommand && (args.Length != 2 || args[1] is not ("reference" or "demo" or "test")))',
        '    throw new ArgumentException("Usage: --seed-profile reference|demo|test");',
        'var builder = WebApplication.CreateBuilder(seedCommand ? Array.Empty<string>() : args);',
        "builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));",
        f"builder.Services.AddDbContext<{prefix}DbContext>(options =>",
        '    options.UseNpgsql(builder.Configuration.GetConnectionString("Application")',
        '        ?? throw new InvalidOperationException("Configure ConnectionStrings__Application.")));',
    ]

    if has_actions:
        lines = ["using App.Web.Generated;"] + lines
    if workspace_assignment:
        lines = [line.replace(".AddDbContext<", ".AddDbContextFactory<") for line in lines]
    if action_startup or workspace_assignment:
        index = lines.index("var builder = WebApplication.CreateBuilder(seedCommand ? Array.Empty<string>() : args);")
        lines[index:index + 1] = [
            'var verifyActions = args.Length == 1 && args[0] == "--verify-actions";',
            "var builder = WebApplication.CreateBuilder(seedCommand || verifyActions ? Array.Empty<string>() : args);",
        ]
    if has_queries or action_startup:
        lines = ["using Microsoft.AspNetCore.Authentication.JwtBearer;"] + lines
        lines.extend([
            "var workspaceId = Guid.Empty;",
            "if (!seedCommand)",
            "{",
            '    var authority = builder.Configuration["Auth:Authority"];',
            '    var audience = builder.Configuration["Auth:Audience"];',
            '    if (!Uri.TryCreate(authority, UriKind.Absolute, out var issuer) || issuer.Scheme != "https" || string.IsNullOrWhiteSpace(audience))',
            '        throw new InvalidOperationException("Configure Auth__Authority (HTTPS) and Auth__Audience.");',
            '    if (!Guid.TryParse(builder.Configuration["Auth:WorkspaceId"], out workspaceId) || workspaceId == Guid.Empty)',
            '        throw new InvalidOperationException("Configure Auth__WorkspaceId for the dedicated application database.");',
            '    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>',
            '    {',
            '        options.Authority = authority;',
            '        options.Audience = audience;',
            '        options.RequireHttpsMetadata = true;',
            '        options.MapInboundClaims = false;',
            '        options.TokenValidationParameters.RoleClaimType = "role";',
            '        options.TokenValidationParameters.NameClaimType = "sub";',
            '    });',
            '    builder.Services.AddAuthorization();',
            "}",
        ])

    if workspace_assignment:
        issuer = lines.index('        options.Authority = authority;')
        # The dedicated assignment routes verify their token with ControlApi, not the query issuer.
        lines[issuer:issuer] = [
            "        options.Events.OnMessageReceived = context =>",
            "        {",
            "            var name = context.HttpContext.GetEndpoint()?.Metadata",
            "                .GetMetadata<Microsoft.AspNetCore.Routing.IEndpointNameMetadata>()?.EndpointName;",
            '            if (name is "crm_leads_assign" or "crm_leads_assignment_version") context.NoResult();',
            "            return Task.CompletedTask;",
            "        };",
        ]

    if has_actions:
        lines.append("builder.Services.AddBusinessActionHandlers();")
    if action_startup:
        lines.append("if (!seedCommand) BusinessActionEndpoints.RegisterDeveloperHandlers(builder.Services);")
    if workspace_assignment:
        lines.append("if (!seedCommand) builder.RegisterWorkspaceAssignment();")
    lines.append("var app = builder.Build();")
    lines.extend([
        "if (seedCommand)",
        "{",
        "    await using var scope = app.Services.CreateAsyncScope();",
        f"    var db = scope.ServiceProvider.GetRequiredService<{prefix}DbContext>();",
        "    var result = await SeedFixtureApplier.ApplyAsync(db, args[1], CancellationToken.None);",
        "    Console.WriteLine(JsonSerializer.Serialize(result));",
        "    return;",
        "}",
    ])
    if has_queries or action_startup:
        lines.extend(["app.UseAuthentication();", "app.UseAuthorization();"])
    if has_queries:
        lines.append("app.MapBusinessQueries(workspaceId);")
    if action_startup:
        lines.append("app.MapConfiguredBusinessActions(workspaceId);")
    if workspace_assignment:
        lines.append("app.MapWorkspaceAssignment(workspaceId);")
    if action_startup or workspace_assignment:
        lines.append('if (verifyActions) { Console.WriteLine("Verified configured business actions."); return; }')
    lines.extend([
        'app.MapGet("/health", () => Results.Ok(new { status = "ok", stage = "query-starter" }));',
        "app.Run();",
    ])
    return "\n".join(lines) + "\n"
