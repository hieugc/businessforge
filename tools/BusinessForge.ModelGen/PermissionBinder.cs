using System.Text.Json;

/// <summary>
/// Resolves role inheritance and feature grants into a deterministic, deny-by-default permission matrix.
/// This binder is pure and performs no I/O.
/// </summary>
internal static class PermissionBinder
{
    private static readonly HashSet<string> Actions = new(StringComparer.Ordinal)
    {
        "List", "Read", "Create", "Update", "Delete", "Execute"
    };

    internal static IReadOnlyList<PermissionMatrix> Bind(
        JsonElement manifest,
        IReadOnlyDictionary<string, JsonElement> entities,
        IReadOnlyDictionary<string, FeatureContract> features)
    {
        var roles = ReadArray(manifest, "roles")
            .Select(role => new RoleDefinition(
                RequiredString(role, "id"),
                ReadStringArray(role, "parents")))
            .ToDictionary(role => role.Id, StringComparer.Ordinal);

        var directGrants = roles.Keys.ToDictionary(
            roleId => roleId,
            _ => new List<PermissionGrant>(),
            StringComparer.Ordinal);

        foreach (var grantElement in ReadArray(manifest, "grants"))
        {
            var roleId = RequiredString(grantElement, "roleId");
            if (!directGrants.TryGetValue(roleId, out var roleGrants))
                throw new InvalidOperationException($"Unknown permission role: {roleId}");

            var featureId = RequiredString(grantElement, "featureId");
            if (!features.TryGetValue(featureId, out var feature))
                throw new InvalidOperationException($"Unknown permission feature: {featureId}");
            if (feature.EntityId is null || !entities.TryGetValue(feature.EntityId, out var entity))
                throw new InvalidOperationException($"Permission feature must reference an entity: {featureId}");

            var action = RequiredString(grantElement, "action");
            if (!Actions.Contains(action))
                throw new InvalidOperationException($"Unsupported permission action: {action}");
            ValidateActionForFeature(action, feature, featureId);

            var scopeKind = RequiredString(grantElement, "scopeKind");
            var scopeFieldId = OptionalString(grantElement, "scopeFieldId");
            if (scopeKind == "owner")
            {
                if (string.IsNullOrWhiteSpace(scopeFieldId))
                    throw new InvalidOperationException($"{featureId}: owner scope requires scopeFieldId");
                var fields = entity.TryGetProperty("fields", out var fieldArray) && fieldArray.ValueKind == JsonValueKind.Array
                    ? fieldArray.EnumerateArray().ToArray()
                    : [];
                var scopeField = fields.FirstOrDefault(field => OptionalString(field, "id") == scopeFieldId);
                if (scopeField.ValueKind == JsonValueKind.Undefined)
                    throw new InvalidOperationException($"{featureId}: Unknown permission scope field: {scopeFieldId}");
                if (RequiredString(scopeField, "type") != "uuid")
                    throw new InvalidOperationException($"{featureId}: Owner scope field must be uuid: {scopeFieldId}");
            }
            else if (scopeKind is not ("workspace" or "global"))
            {
                throw new InvalidOperationException($"Unsupported permission scope: {scopeKind}");
            }

            roleGrants.Add(new PermissionGrant(roleId, featureId, action, scopeKind, scopeFieldId));
        }

        foreach (var role in roles.Values)
        {
            foreach (var parent in role.Parents)
            {
                if (!roles.ContainsKey(parent))
                    throw new InvalidOperationException($"{role.Id}: Unknown parent role: {parent}");
            }
        }

        var cache = new Dictionary<string, IReadOnlyList<PermissionGrant>>(StringComparer.Ordinal);
        var visiting = new HashSet<string>(StringComparer.Ordinal);

        IReadOnlyList<PermissionGrant> Expand(string roleId)
        {
            if (cache.TryGetValue(roleId, out var cached))
                return cached;
            if (!visiting.Add(roleId))
                throw new InvalidOperationException($"Role inheritance cycle: {string.Join(" -> ", visiting)} -> {roleId}");

            var expanded = new List<PermissionGrant>();
            foreach (var parent in roles[roleId].Parents.OrderBy(value => value, StringComparer.Ordinal))
                expanded.AddRange(Expand(parent));

            expanded.AddRange(directGrants[roleId]);
            visiting.Remove(roleId);

            var normalized = new List<PermissionGrant>();
            foreach (var group in expanded.GroupBy(
                grant => (grant.FeatureId, grant.Action),
                EqualityComparer<(string FeatureId, string Action)>.Default))
            {
                var variants = group
                    .Select(grant => (grant.ScopeKind, grant.ScopeFieldId))
                    .Distinct()
                    .ToArray();
                if (variants.Length > 1)
                    throw new InvalidOperationException($"{roleId}: Conflicting permission scopes for {group.Key.FeatureId}/{group.Key.Action}");
                var variant = variants[0];
                normalized.Add(new PermissionGrant(
                    roleId, group.Key.FeatureId, group.Key.Action, variant.ScopeKind, variant.ScopeFieldId));
            }

            var result = normalized
                .OrderBy(grant => grant.FeatureId, StringComparer.Ordinal)
                .ThenBy(grant => grant.Action, StringComparer.Ordinal)
                .ThenBy(grant => grant.ScopeKind, StringComparer.Ordinal)
                .ThenBy(grant => grant.ScopeFieldId, StringComparer.Ordinal)
                .ToArray();
            cache.Add(roleId, result);
            return result;
        }

        return roles.Keys
            .OrderBy(roleId => roleId, StringComparer.Ordinal)
            .Select(roleId => new PermissionMatrix(roleId, Expand(roleId)))
            .ToArray();
    }

    internal static PermissionPolicy GetRequiredPolicy(
        PermissionMatrix matrix,
        string featureId,
        string action)
    {
        var grant = matrix.Grants.SingleOrDefault(item =>
            item.FeatureId == featureId && item.Action == action);
        if (grant is null)
            throw new InvalidOperationException($"Permission denied: role '{matrix.RoleId}' has no {action} grant for {featureId}");

        var scopeSuffix = grant.ScopeFieldId is null ? grant.ScopeKind : $"{grant.ScopeKind}:{grant.ScopeFieldId}";
        var key = $"policy.{featureId}.{action.ToLowerInvariant()}.{scopeSuffix.ToLowerInvariant()}";
        return new PermissionPolicy(key, featureId, action, grant.ScopeKind, grant.ScopeFieldId);
    }

    private static void ValidateActionForFeature(string action, FeatureContract feature, string featureId)
    {
        if (action == "List" && feature.Kind != "query")
            throw new InvalidOperationException($"List permission requires a query feature: {featureId}");
        if ((action is "Create" or "Update" or "Delete" or "Execute") && feature.Kind == "query")
            throw new InvalidOperationException($"{action} permission requires an action or CRUD feature: {featureId}");
    }

    private static JsonElement[] ReadArray(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
            return [];
        if (value.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{property} must be an array");
        return value.EnumerateArray().ToArray();
    }

    private static string[] ReadStringArray(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
            return [];
        if (value.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{property} must be an array");
        var items = value.EnumerateArray().Select(item =>
            item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString())
                ? item.GetString()!
                : throw new InvalidOperationException($"{property} values must be non-empty strings")).ToArray();
        if (items.Distinct(StringComparer.Ordinal).Count() != items.Length)
            throw new InvalidOperationException($"Duplicate {property} reference");
        return items;
    }

    private static string RequiredString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw new InvalidOperationException($"Missing or invalid {property}");

    private static string? OptionalString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

internal sealed record RoleDefinition(string Id, IReadOnlyList<string> Parents);

internal sealed record PermissionGrant(
    string RoleId,
    string FeatureId,
    string Action,
    string ScopeKind,
    string? ScopeFieldId);

internal sealed record PermissionMatrix(
    string RoleId,
    IReadOnlyList<PermissionGrant> Grants);

internal sealed record PermissionPolicy(
    string Key,
    string FeatureId,
    string Action,
    string ScopeKind,
    string? ScopeFieldId);

internal sealed record ManifestSemanticContracts(
    string Project,
    IReadOnlyList<WorkflowContract> Workflows,
    IReadOnlyList<PermissionMatrix> PermissionMatrices);
