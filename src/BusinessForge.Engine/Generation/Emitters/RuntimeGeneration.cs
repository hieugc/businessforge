using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BusinessForge.Engine.Generation.Emitters;

/// <summary>
/// Compiles custom action contracts and emits BusinessActionContracts.g.cs + registration helpers.
/// Replaces action compilation/emission in scripts/runtime_generation.py.
/// </summary>
public static partial class RuntimeGeneration
{
    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9_.-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex OperationIdRegex();

    public sealed record ActionCompilationResult(List<JsonObject> Actions, List<JsonObject> Skipped);

    public static ActionCompilationResult CompileActions(JsonObject ir)
    {
        var actions = new List<JsonObject>();
        var skipped = new List<JsonObject>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        var operations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var features = (ir["features"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .OrderBy(f => f["id"]?.GetValue<string>() ?? "", StringComparer.Ordinal);

        foreach (var feature in features)
        {
            if (feature["kind"]?.GetValue<string>() != "action" || feature["implementation"]?.GetValue<string>() != "custom")
                continue;

            var name = RuntimeTypes.Pascal(feature["name"]?.GetValue<string>() ?? "");
            if (!names.Add(name))
                throw new InvalidOperationException($"Duplicate custom action name: {name}");

            var featureId = feature["id"]?.GetValue<string>();
            if (string.IsNullOrEmpty(featureId))
            {
                skipped.Add(new JsonObject { ["featureId"] = null, ["reason"] = "UNSUPPORTED_ACTION_CONTRACT" });
                continue;
            }

            try
            {
                var inputs = (feature["input"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
                var outputs = (feature["output"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
                if (outputs.Count == 0)
                    throw new InvalidOperationException("Custom action requires a typed output");

                var properties = new List<JsonObject>();
                foreach (var p in inputs)
                {
                    var prop = RuntimeTypes.Pascal(p["name"]!.GetValue<string>());
                    var typeName = RuntimeTypes.CSharpType(p["typeRef"]!.GetValue<string>(), ir);
                    if (p["collection"]?.GetValue<bool>() == true) typeName = $"IReadOnlyList<{typeName}>";
                    if (p["required"]?.GetValue<bool>() != true) typeName += "?";
                    properties.Add(new JsonObject { ["name"] = prop, ["type"] = typeName });
                }

                var outputTypes = new List<string>();
                foreach (var o in outputs)
                {
                    var typeName = RuntimeTypes.CSharpType(o["typeRef"]!.GetValue<string>(), ir);
                    if (o["collection"]?.GetValue<bool>() == true) typeName = $"IReadOnlyList<{typeName}>";
                    if (o["required"]?.GetValue<bool>() != true) typeName += "?";
                    outputTypes.Add(typeName);
                }
                if (outputTypes.Count != 1)
                    throw new InvalidOperationException("Custom action requires exactly one output");

                var api = feature["api"]?.AsObject() ?? new JsonObject();
                var op = api["operationId"]?.GetValue<string>();
                if (!string.IsNullOrEmpty(op))
                {
                    if (!OperationIdRegex().IsMatch(op)) throw new InvalidOperationException("Invalid operation ID");
                    if (!operations.Add(op)) throw new InvalidOperationException("Duplicate action operation ID");
                }

                names.Add(name);
                var policy = ActionInvariantEmitter.ActionInvariantPolicy(ir, feature, properties);
                var action = new JsonObject
                {
                    ["featureId"] = featureId,
                    ["name"] = name,
                    ["requestType"] = name + "Request",
                    ["responseType"] = outputTypes[0],
                    ["handlerInterface"] = "I" + name + "Handler",
                    ["input"] = new JsonArray(properties.Select(p => p.DeepClone()).ToArray()),
                    ["api"] = api.DeepClone(),
                    ["steps"] = new JsonArray(((feature["steps"] as JsonArray) ?? []).Select(s => s?.DeepClone()).ToArray()),
                    ["handlerRegistrationRequired"] = true,
                    ["endpointEnabled"] = false,
                    ["readinessVerifier"] = "Demand" + name + "Handler",
                    ["invariantRules"] = new JsonArray(policy.InvariantRules.Select(r => r.DeepClone()).ToArray()),
                    ["unsupportedInvariantRuleIds"] = new JsonArray(policy.UnsupportedInvariantRuleIds.Select(u => JsonValue.Create(u)).ToArray()),
                    ["invariantGateRequired"] = policy.InvariantGateRequired
                };
                actions.Add(action);
            }
            catch
            {
                skipped.Add(new JsonObject { ["featureId"] = featureId, ["reason"] = "UNSUPPORTED_ACTION_CONTRACT" });
            }
        }
        return new ActionCompilationResult(actions, skipped);
    }

    public static string EmitActionContracts(IReadOnlyList<JsonObject> actions, string repoRoot)
    {
        var lines = new List<string>
        {
            "// <auto-generated> BusinessForge action contracts; implement handlers in Custom source. </auto-generated>",
            "#nullable enable", "using System;", "using System.Collections.Generic;",
            "using System.Threading;", "using System.Threading.Tasks;",
            "using BusinessForge.Generated.Models;", "namespace App.Application.Features.Actions;", "",
            "public sealed record BusinessActionContext(Guid WorkspaceId, Guid ActorId, string CorrelationId, string? IdempotencyKey);",
            "public interface IBusinessActionHandlerDescriptor { string FeatureId { get; } Type RequestType { get; } Type ResponseType { get; } }",
            "public interface IBusinessActionHandler<TRequest, TResponse> : IBusinessActionHandlerDescriptor",
            "{",
            "    Type IBusinessActionHandlerDescriptor.RequestType => typeof(TRequest);",
            "    Type IBusinessActionHandlerDescriptor.ResponseType => typeof(TResponse);",
            "    Task<TResponse> HandleAsync(TRequest request, BusinessActionContext context, CancellationToken cancellationToken);",
            "}",
            "public interface IBusinessActionHandlerRegistry",
            "{",
            "    IBusinessActionHandler<TRequest, TResponse> GetRequired<TRequest, TResponse>(string featureId);",
            "}",
            "public sealed class BusinessActionHandlerRegistry(IEnumerable<IBusinessActionHandlerDescriptor> handlers,",
            "    IEnumerable<IBusinessActionInvariantDescriptor> invariants) : IBusinessActionHandlerRegistry",
            "{",
            "    private readonly IReadOnlyDictionary<string, IBusinessActionHandlerDescriptor> _handlers = Build(handlers);",
            "    private static IReadOnlyDictionary<string, IBusinessActionHandlerDescriptor> Build(IEnumerable<IBusinessActionHandlerDescriptor> handlers)",
            "    {",
            "        var map = new Dictionary<string, IBusinessActionHandlerDescriptor>(StringComparer.Ordinal);",
            "        foreach (var handler in handlers)",
            "            if (!map.TryAdd(handler.FeatureId, handler)) throw new InvalidOperationException($\"Duplicate action handler: {handler.FeatureId}\");",
            "        return map;",
            "    }",
            "    public IBusinessActionHandler<TRequest, TResponse> GetRequired<TRequest, TResponse>(string featureId)",
            "    {",
            "        if (!_handlers.TryGetValue(featureId, out var handler)) throw new InvalidOperationException($\"No action handler registered for {featureId}.\");",
            "        if (handler is not IBusinessActionHandler<TRequest, TResponse> typed) throw new InvalidOperationException($\"Action handler contract mismatch for {featureId}.\");",
            "        var policy = BusinessActionPolicies.Get(featureId);",
            "        if (policy.Unsupported.Count != 0 || (policy.RequiresValidation && policy.Rules.Count == 0))",
            "            throw new InvalidOperationException($\"No executable invariant policy for {featureId}.\");",
            "        var registered = new Dictionary<string, IBusinessActionInvariant<TRequest>>(StringComparer.Ordinal);",
            "        foreach (var invariant in invariants)",
            "        {",
            "            if (invariant.FeatureId != featureId) continue;",
            "            if (invariant is not IBusinessActionInvariant<TRequest> check || !registered.TryAdd(check.RuleId, check))",
            "                throw new InvalidOperationException($\"Duplicate or mismatched action invariant for {featureId}.\");",
            "        }",
            "        if (registered.Count != policy.Rules.Count)",
            "            throw new InvalidOperationException($\"Incomplete or unexpected action invariants for {featureId}.\");",
            "        var checks = new List<(BusinessActionViolation, IBusinessActionInvariant<TRequest>)>();",
            "        foreach (var rule in policy.Rules)",
            "        {",
            "            if (!registered.TryGetValue(rule.RuleId, out var check))",
            "                throw new InvalidOperationException($\"No action invariant registered for {rule.RuleId}.\");",
            "            checks.Add((rule, check));",
            "        }",
            "        return new GuardedBusinessActionHandler<TRequest, TResponse>(typed, checks);",
            "    }",
            "}", ""
        };
        lines.AddRange(ActionInvariantEmitter.EmitInvariantGate(actions, repoRoot));
        foreach (var action in actions)
        {
            var fields = string.Join(", ", (action["input"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(p => $"{p["type"]!.GetValue<string>()} {p["name"]!.GetValue<string>()}"));
            var reqType = action["requestType"]!.GetValue<string>();
            var respType = action["responseType"]!.GetValue<string>();
            var iface = action["handlerInterface"]!.GetValue<string>();
            var fidLit = RuntimeTypes.Literal(action["featureId"]!.GetValue<string>());
            lines.Add($"public sealed record {reqType}({fields});");
            lines.Add($"public interface {iface} : IBusinessActionHandler<{reqType}, {respType}>");
            lines.Add("{");
            lines.Add($"    string IBusinessActionHandlerDescriptor.FeatureId => {fidLit};");
            lines.Add("}");
            lines.Add("");
            if ((action["invariantRules"] as JsonArray)?.Count > 0)
            {
                lines.Add($"public interface I{action["name"]!.GetValue<string>()}Invariant : IBusinessActionInvariant<{reqType}>");
                lines.Add("{");
                lines.Add($"    string IBusinessActionInvariantDescriptor.FeatureId => {fidLit};");
                lines.Add("}");
                lines.Add("");
            }
        }
        return string.Join("\n", lines) + "\n";
    }

    public static string EmitActionRegistration(IReadOnlyList<JsonObject> actions)
    {
        var lines = new List<string>
        {
            "// <auto-generated> Explicit DI registration helpers for custom handlers. </auto-generated>",
            "using System;", "using App.Application.Features.Actions;", "using BusinessForge.Generated.Models;",
            "using Microsoft.Extensions.DependencyInjection;",
            "namespace App.Web.Generated;", "",
            "public static class BusinessActionHandlerRegistration",
            "{",
            "    public static IServiceCollection AddBusinessActionHandlers(this IServiceCollection services)",
            "    {",
            "        services.AddScoped<IBusinessActionHandlerRegistry, BusinessActionHandlerRegistry>();",
            "        return services;",
            "    }"
        };
        foreach (var action in actions)
        {
            var name = action["name"]!.GetValue<string>();
            var iface = action["handlerInterface"]!.GetValue<string>();
            var reqType = action["requestType"]!.GetValue<string>();
            var respType = action["responseType"]!.GetValue<string>();
            var fidLit = RuntimeTypes.Literal(action["featureId"]!.GetValue<string>());
            lines.AddRange([
                $"    public static IServiceCollection Add{name}Handler<THandler>(this IServiceCollection services)",
                $"        where THandler : class, {iface}",
                "    {",
                "        services.AddScoped<IBusinessActionHandlerDescriptor, THandler>();",
                "        return services;",
                "    }",
                $"    public static void Demand{name}Handler(this IServiceProvider provider)",
                "    {",
                "        using var scope = provider.CreateScope();",
                "        var registry = scope.ServiceProvider.GetRequiredService<IBusinessActionHandlerRegistry>();",
                $"        _ = registry.GetRequired<{reqType}, {respType}>({fidLit});",
                "    }"
            ]);
            if ((action["invariantRules"] as JsonArray)?.Count > 0)
            {
                lines.AddRange([
                    $"    public static IServiceCollection Add{name}Invariant<TInvariant>(this IServiceCollection services)",
                    $"        where TInvariant : class, I{name}Invariant",
                    "    {",
                    "        services.AddScoped<IBusinessActionInvariantDescriptor, TInvariant>();",
                    "        return services;",
                    "    }"
                ]);
            }
        }
        lines.Add("}");
        lines.Add("");
        return string.Join("\n", lines);
    }
}
