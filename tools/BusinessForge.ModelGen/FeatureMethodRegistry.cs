using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

/// <summary>Typed parameter information stored in the callable symbol table.</summary>
public sealed record CallableParameterDescriptor(
    string Id,
    string Name,
    string TypeRef,
    bool Required,
    bool Collection);

/// <summary>
/// Immutable callable metadata shared by feature calls and reusable custom/generated methods.
/// Side-effect and scope are explicit declarations; the registry never infers them from names.
/// </summary>
public sealed record CallableDescriptor(
    string Id,
    string Kind,
    string Version,
    IReadOnlyList<CallableParameterDescriptor> Input,
    string? OutputType,
    bool OutputCollection,
    bool IsAsync,
    string SideEffect,
    string Scope,
    string Implementation,
    string HandlerKey,
    string SourcePath);

/// <summary>
/// Stable-ID/version index for business features and reusable methods. Call sites resolve
/// an exact signature and scope before code generation; no reflection or runtime guessing.
/// </summary>
public sealed class FeatureMethodRegistry
{
    private static readonly Regex StableIdPattern = new(
        @"^[A-Za-z][A-Za-z0-9_.-]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex VersionPattern = new(
        @"^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly HashSet<string> SideEffects = new(StringComparer.Ordinal)
    {
        "pure", "read", "write", "external", "background"
    };
    private static readonly HashSet<string> Scopes = new(StringComparer.Ordinal)
    {
        "global", "workspace", "owner", "unspecified"
    };
    private static readonly HashSet<string> Implementations = new(StringComparer.Ordinal)
    {
        "generated", "custom", "builtin"
    };

    private readonly IReadOnlyDictionary<(string Id, string Version), CallableDescriptor> _index;
    private readonly IReadOnlyList<CallableDescriptor> _descriptors;

    private FeatureMethodRegistry(
        IReadOnlyDictionary<(string Id, string Version), CallableDescriptor> index,
        IReadOnlyList<CallableDescriptor> descriptors)
    {
        _index = index;
        _descriptors = descriptors;
    }

    public IReadOnlyList<CallableDescriptor> Descriptors => _descriptors;

    public static FeatureMethodRegistry Build(
        IEnumerable<CallableDescriptor> features,
        IEnumerable<CallableDescriptor> methods)
    {
        ArgumentNullException.ThrowIfNull(features);
        ArgumentNullException.ThrowIfNull(methods);

        var index = new Dictionary<(string Id, string Version), CallableDescriptor>();
        var descriptors = new List<CallableDescriptor>();

        Add(features, "feature");
        Add(methods, "method");

        var ordered = descriptors
            .OrderBy(item => item.Id, StringComparer.Ordinal)
            .ThenBy(item => item.Version, StringComparer.Ordinal)
            .ToArray();
        return new FeatureMethodRegistry(
            new ReadOnlyDictionary<(string Id, string Version), CallableDescriptor>(index),
            Array.AsReadOnly(ordered));

        void Add(IEnumerable<CallableDescriptor> source, string expectedKind)
        {
            foreach (var descriptor in source)
            {
                if (descriptor is null)
                    throw new InvalidOperationException("Callable registry cannot contain null descriptors.");
                var frozen = ValidateAndFreeze(descriptor, expectedKind);
                var key = (frozen.Id, frozen.Version);
                if (!index.TryAdd(key, frozen))
                    throw new InvalidOperationException(
                        "Duplicate callable ID/version: " + frozen.Id + "@" + frozen.Version);
                descriptors.Add(frozen);
            }
        }
    }

    public static FeatureMethodRegistry BuildFromContracts(
        IEnumerable<FeatureContract> features,
        IEnumerable<MethodContract> methods)
    {
        ArgumentNullException.ThrowIfNull(features);
        ArgumentNullException.ThrowIfNull(methods);
        return Build(features.Select(FromFeature), methods.Select(FromMethod));
    }

    private static CallableDescriptor FromFeature(FeatureContract feature)
    {
        if (feature.Output.Count > 1)
            throw new InvalidOperationException(
                "Callable feature output must contain at most one value: " + feature.Id);
        var output = feature.Output.SingleOrDefault();
        return new CallableDescriptor(
            feature.Id, "feature", feature.Version,
            feature.Input.Select(ToParameter).ToArray(),
            output?.TypeRef, output?.Collection ?? false,
            feature.IsAsync, feature.SideEffect, feature.Scope,
            feature.Implementation, feature.HandlerKey, feature.SourcePath);
    }

    private static CallableDescriptor FromMethod(MethodContract method)
    {
        if (method.Output.Count > 1)
            throw new InvalidOperationException(
                "Callable method output must contain at most one value: " + method.Id);
        var output = method.Output.SingleOrDefault();
        return new CallableDescriptor(
            method.Id, "method", method.Version,
            method.Input.Select(ToParameter).ToArray(),
            output?.TypeRef, output?.Collection ?? false,
            method.IsAsync, method.SideEffect, method.Scope,
            method.Implementation, method.HandlerKey, method.SourcePath);
    }

    private static CallableParameterDescriptor ToParameter(FeatureParameter parameter) =>
        new(parameter.Id, parameter.Name, parameter.TypeRef, parameter.Required, parameter.Collection);

    public CallableDescriptor Resolve(
        string id,
        string version,
        IReadOnlyList<CallableParameterDescriptor> expectedInput,
        string? expectedOutputType,
        bool expectedOutputCollection,
        string expectedScope,
        bool requireAsync)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(version))
            throw new ArgumentException("Callable ID and version are required.");
        if (!_index.TryGetValue((id, version), out var descriptor))
            throw new InvalidOperationException("Unknown callable: " + id + "@" + version);

        if (expectedInput is null ||
            !descriptor.Input.SequenceEqual(expectedInput))
            throw new InvalidOperationException(
                "Callable input signature mismatch for " + id + "@" + version);
        if (!string.Equals(descriptor.OutputType, expectedOutputType, StringComparison.Ordinal) ||
            descriptor.OutputCollection != expectedOutputCollection)
            throw new InvalidOperationException(
                "Callable output signature mismatch for " + id + "@" + version);
        if (!string.Equals(descriptor.Scope, expectedScope, StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Callable scope mismatch for " + id + "@" + version);
        if (requireAsync && !descriptor.IsAsync)
            throw new InvalidOperationException(
                "Callable must be awaitable: " + id + "@" + version);

        return descriptor;
    }

    public CallableDescriptor ResolveCall(
        string id,
        string version,
        IReadOnlyList<CallableParameterDescriptor> expectedInput,
        string expectedScope,
        bool requireAsync)
    {
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(version))
            throw new ArgumentException("Callable ID and version are required.");
        if (!_index.TryGetValue((id, version), out var descriptor))
            throw new InvalidOperationException("Unknown callable: " + id + "@" + version);
        if (expectedInput is null || !descriptor.Input.SequenceEqual(expectedInput))
            throw new InvalidOperationException(
                "Callable input signature mismatch for " + id + "@" + version);
        if (!string.Equals(descriptor.Scope, expectedScope, StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Callable scope mismatch for " + id + "@" + version);
        if (requireAsync && !descriptor.IsAsync)
            throw new InvalidOperationException(
                "Callable must be awaitable: " + id + "@" + version);
        return descriptor;
    }

    private static CallableDescriptor ValidateAndFreeze(
        CallableDescriptor descriptor,
        string expectedKind)
    {
        if (!string.Equals(descriptor.Kind, expectedKind, StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Expected callable kind '" + expectedKind + "' for " + descriptor.Id);
        if (string.IsNullOrWhiteSpace(descriptor.Id) || !StableIdPattern.IsMatch(descriptor.Id))
            throw new InvalidOperationException("Invalid callable stable ID: " + descriptor.Id);
        if (string.IsNullOrWhiteSpace(descriptor.Version) || !VersionPattern.IsMatch(descriptor.Version))
            throw new InvalidOperationException("Invalid callable version for " + descriptor.Id);
        if (!SideEffects.Contains(descriptor.SideEffect))
            throw new InvalidOperationException("Invalid side-effect declaration for " + descriptor.Id);
        if (!Scopes.Contains(descriptor.Scope))
            throw new InvalidOperationException("Invalid scope declaration for " + descriptor.Id);
        if (!Implementations.Contains(descriptor.Implementation))
            throw new InvalidOperationException("Invalid implementation kind for " + descriptor.Id);
        if (string.IsNullOrWhiteSpace(descriptor.HandlerKey) || !StableIdPattern.IsMatch(descriptor.HandlerKey))
            throw new InvalidOperationException("Invalid handler key for " + descriptor.Id);
        if (string.IsNullOrWhiteSpace(descriptor.SourcePath))
            throw new InvalidOperationException("Callable source path is required for " + descriptor.Id);
        if (descriptor.Input is null)
            throw new InvalidOperationException("Callable input signature is required for " + descriptor.Id);

        var input = descriptor.Input.ToArray();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var parameter in input)
        {
            if (parameter is null ||
                string.IsNullOrWhiteSpace(parameter.Id) ||
                string.IsNullOrWhiteSpace(parameter.Name) ||
                string.IsNullOrWhiteSpace(parameter.TypeRef))
                throw new InvalidOperationException("Invalid callable input parameter for " + descriptor.Id);
            if (!ids.Add(parameter.Id) || !names.Add(parameter.Name))
                throw new InvalidOperationException("Duplicate callable input parameter ID/name for " + descriptor.Id);
        }

        if (descriptor.OutputCollection && string.IsNullOrWhiteSpace(descriptor.OutputType))
            throw new InvalidOperationException("Collection output requires an output type for " + descriptor.Id);

        return descriptor with { Input = Array.AsReadOnly(input) };
    }
}
