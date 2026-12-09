using System.Globalization;
using System.Text.Json;

/// <summary>
/// Explicitly translates a bounded subset of historical feature steps to a typed preview.
/// The source feature stays authoritative; it is not a runnable workflow or an effect executor.
/// </summary>
internal static class LegacyFlowNormalizer
{
    internal static BusinessFlow Normalize(JsonElement manifest, JsonElement definition, JsonElement legacy,
        string flowId, string flowVersion, FeatureMethodRegistry registry)
    {
        if (new[] { "inputs", "nodes", "edges" }.Any(key => definition.TryGetProperty(key, out _)))
            throw Error("cannot combine legacyFeature with explicit inputs, nodes or edges.");

        var featureId = Read(legacy, "id");
        var version = Read(legacy, "version");
        var source = registry.Descriptors.SingleOrDefault(d =>
            d.Id == featureId && d.Version == version && d.Kind == "feature")
            ?? throw Error($"unknown legacy feature {featureId}@{version}.");
        var raw = manifest.GetProperty("features").EnumerateArray().Single(feature =>
            Read(feature, "id") == featureId &&
            (feature.TryGetProperty("version", out var refVersion) ? refVersion.GetString() : "1.0.0") == version);
        var steps = raw.GetProperty("steps").EnumerateArray().Select(value => value.GetString()!).ToArray();
        if (steps.Length is 0 or > 254)
            throw Error("legacy feature requires 1–254 ordered steps.");

        var inputs = source.Input.OrderBy(port => port.Id, StringComparer.Ordinal).Select(port =>
        {
            if (!port.Required || port.Collection || port.TypeRef is not ("bool" or "string" or "uuid" or "int"))
                throw Error($"legacy feature input {port.Id} is not a supported required scalar.");
            return new FlowInput(port.Id, port.TypeRef);
        }).ToArray();
        var indexedInputs = inputs.ToDictionary(input => input.Id, StringComparer.Ordinal);
        var aliases = new Dictionary<string, (string Id, string Version)>(StringComparer.Ordinal);
        if (legacy.TryGetProperty("aliases", out var rawAliases))
            foreach (var alias in rawAliases.EnumerateArray())
                if (!aliases.TryAdd(Read(alias, "step"), (Read(alias, "id"), Read(alias, "version"))))
                    throw Error($"duplicate alias for {Read(alias, "step")}.");
        var resolvedAliases = new HashSet<string>(StringComparer.Ordinal);
        var nodes = new List<FlowNode>(steps.Length + 2) { new("start", "start", null, null, null, null) };
        for (int i = 0; i < steps.Length; i++)
        {
            var step = steps[i];
            var nodeId = "step-" + (i + 1).ToString("D3", CultureInfo.InvariantCulture);
            if (step is "authorize" or "validate" or "save")
            {
                nodes.Add(new(nodeId, step, null, null, null, null, step));
                continue;
            }
            var split = step.IndexOf(':');
            if (split <= 0 || split == step.Length - 1)
                throw Error($"unsupported legacy step {step} at {nodeId}.");
            var prefix = step[..split];
            var reference = step[(split + 1)..];
            var (callableId, callableVersion) = prefix switch
            {
                "external-api" or "background" => aliases.TryGetValue(step, out var alias)
                    ? alias : throw Error($"unresolved {step} at {nodeId}; declare an exact legacyFeature alias."),
                "call-feature" or "call-method" => ParseReference(reference),
                _ => throw Error($"unsupported legacy step {step} at {nodeId}.")
            };
            if (prefix is "external-api" or "background") resolvedAliases.Add(step);
            var descriptor = registry.Descriptors.SingleOrDefault(d => d.Id == callableId && d.Version == callableVersion)
                ?? throw Error($"unresolved {step} at {nodeId}; callable {callableId}@{callableVersion} does not exist.");
            var effect = prefix switch { "external-api" => "external", "background" => "background", _ => null };
            if (descriptor.Scope != source.Scope || !descriptor.IsAsync ||
                (prefix == "call-method" && descriptor.Kind != "method") ||
                (effect is not null && descriptor.SideEffect != effect))
                throw Error($"incompatible callable {callableId}@{callableVersion} for {step} at {nodeId}; " +
                    "check scope, async behavior, kind and side effect.");
            var bindings = descriptor.Input
                .Where(port => port.Required || indexedInputs.ContainsKey(port.Id))
                .OrderBy(port => port.Id, StringComparer.Ordinal).Select(port =>
            {
                if (port.Collection || !indexedInputs.TryGetValue(port.Id, out var input) || input.Type != port.TypeRef)
                    throw Error($"no compatible source parameter for {step} input {port.Id} at {nodeId}.");
                return new FlowBinding(port.Id, input.Id, null);
            }).ToArray();
            var type = prefix switch
            {
                "external-api" => "externalCall",
                "background" => "enqueueBackground",
                // Historical call-feature tokens may identify a reusable Method (AssignLead does).
                _ => descriptor.Kind == "method" ? "executeMethod" : "executeFeature"
            };
            nodes.Add(new(nodeId, type, null,
                new(descriptor.Id, descriptor.Version, descriptor.Kind, descriptor.Input, descriptor.Output),
                bindings, null, step));
        }
        if (aliases.Keys.Except(resolvedAliases, StringComparer.Ordinal).Order(StringComparer.Ordinal).FirstOrDefault() is { } unused)
            throw Error($"unused legacy alias: {unused}.");
        nodes.Add(new("end", "end", null, null, null, null));
        var edges = Enumerable.Range(0, nodes.Count - 1).Select(index =>
            new FlowEdge("next-" + index.ToString("D3", CultureInfo.InvariantCulture),
                nodes[index].Id, nodes[index + 1].Id, "next", null)).ToArray();
        return new(flowId, flowVersion, inputs, nodes.ToArray(), edges, new(featureId, version, source.Scope));

        InvalidOperationException Error(string message) => new($"Flow {flowId}: {message}");
    }

    private static string Read(JsonElement item, string key) => item.GetProperty(key).GetString()!;

    private static (string Id, string Version) ParseReference(string reference)
    {
        var separator = reference.LastIndexOf('@');
        return separator > 0 ? (reference[..separator], reference[(separator + 1)..]) : (reference, "1.0.0");
    }
}
