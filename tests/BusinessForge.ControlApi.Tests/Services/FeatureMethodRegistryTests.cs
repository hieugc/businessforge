using Xunit;

public sealed class FeatureMethodRegistryTests
{
    private static CallableParameterDescriptor LeadId(string typeRef = "uuid") =>
        new("leadId", "leadId", typeRef, Required: true, Collection: false);

    private static CallableDescriptor Feature(
        string id,
        string version = "1.0.0",
        string scope = "workspace",
        bool isAsync = true) =>
        new(
            id, "feature", version, new[] { LeadId() },
            new[] { new CallableParameterDescriptor("lead-result", "Lead", "Lead", true, false) },
            isAsync, "read", scope, "generated", "handlers." + id, "features/" + id);

    private static CallableDescriptor Method(
        string id,
        string version = "1.0.0",
        bool isAsync = true) =>
        new(
            id, "method", version, new[] { LeadId() },
            new[] { new CallableParameterDescriptor("allowed", "Allowed", "bool", true, false) },
            isAsync, "pure", "workspace", "custom", "methods." + id, "methods/" + id);

    [Fact]
    public void Registry_indexes_feature_and_method_callables_by_stable_id_and_version()
    {
        var feature = Feature("crm.leads.list");
        var method = Method("EnsureLeadAssignable");

        var registry = FeatureMethodRegistry.Build(new[] { feature }, new[] { method });

        Assert.Equal(2, registry.Descriptors.Count);
        Assert.Equal("feature", registry.Resolve(
            feature.Id, feature.Version, feature.Input, feature.Output, feature.Scope, requireAsync: true).Kind);
        Assert.Equal("method", registry.Resolve(
            method.Id, method.Version, method.Input, method.Output, method.Scope, requireAsync: true).Kind);
    }

    [Fact]
    public void Same_callable_id_can_have_multiple_versions_without_aliasing()
    {
        var v1 = Feature("crm.leads.list", version: "1.0.0");
        var v2 = Feature("crm.leads.list", version: "1.1.0");
        var registry = FeatureMethodRegistry.Build(new[] { v1, v2 }, Array.Empty<CallableDescriptor>());

        Assert.Equal("1.0.0", registry.Resolve(
            v1.Id, "1.0.0", v1.Input, v1.Output, v1.Scope, true).Version);
        Assert.Equal("1.1.0", registry.Resolve(
            v2.Id, "1.1.0", v2.Input, v2.Output, v2.Scope, true).Version);
    }

    [Fact]
    public void Signature_type_mismatch_fails_before_callable_resolution()
    {
        var feature = Feature("crm.leads.assign");
        var registry = FeatureMethodRegistry.Build(new[] { feature }, Array.Empty<CallableDescriptor>());

        var error = Assert.Throws<InvalidOperationException>(() => registry.Resolve(
            feature.Id,
            feature.Version,
            new[] { LeadId("string") },
            feature.Output,
            feature.Scope,
            requireAsync: true));
        Assert.Contains("features/crm.leads.assign", error.Message);
    }

    [Fact]
    public void Scope_mismatch_and_non_async_callable_are_rejected()
    {
        var feature = Feature("crm.leads.list", scope: "owner");
        var syncMethod = Method("EnsureLeadAssignable", isAsync: false);
        var registry = FeatureMethodRegistry.Build(new[] { feature }, new[] { syncMethod });

        Assert.Throws<InvalidOperationException>(() => registry.Resolve(
            feature.Id, feature.Version, feature.Input, feature.Output, "workspace", requireAsync: true));
        Assert.Throws<InvalidOperationException>(() => registry.Resolve(
            syncMethod.Id, syncMethod.Version, syncMethod.Input, syncMethod.Output, syncMethod.Scope, requireAsync: true));
    }

    [Fact]
    public void Unknown_version_and_output_signature_mismatch_are_rejected()
    {
        var feature = Feature("crm.leads.list");
        var registry = FeatureMethodRegistry.Build(new[] { feature }, Array.Empty<CallableDescriptor>());

        Assert.Throws<InvalidOperationException>(() => registry.Resolve(
            feature.Id, "2.0.0", feature.Input, feature.Output, feature.Scope, requireAsync: true));
        Assert.Throws<InvalidOperationException>(() => registry.Resolve(
            feature.Id, feature.Version, feature.Input,
            new[] { new CallableParameterDescriptor("contact", "Contact", "Contact", true, false) },
            feature.Scope, requireAsync: true));
    }

    [Fact]
    public void Duplicate_id_and_version_across_features_and_methods_are_rejected()
    {
        var feature = Feature("EnsureLeadAssignable");
        var method = Method("EnsureLeadAssignable");

        Assert.Throws<InvalidOperationException>(() =>
            FeatureMethodRegistry.Build(new[] { feature }, new[] { method }));
    }

    [Fact]
    public void Registry_preserves_multi_value_output_signatures()
    {
        var feature = Feature("crm.leads.composite") with
        {
            Output = new[]
            {
                new CallableParameterDescriptor("lead", "Lead", "Lead", true, false),
                new CallableParameterDescriptor("count", "Count", "int", true, false)
            }
        };
        var registry = FeatureMethodRegistry.Build(new[] { feature }, Array.Empty<CallableDescriptor>());

        var resolved = registry.Resolve(
            feature.Id, feature.Version, feature.Input, feature.Output,
            feature.Scope, requireAsync: true);

        Assert.Equal(2, resolved.Output.Count);
    }

    [Fact]
    public void Multiple_call_sites_resolve_the_same_method_descriptor_instance()
    {
        var method = Method("EnsureLeadAssignable");
        var registry = FeatureMethodRegistry.Build(Array.Empty<CallableDescriptor>(), new[] { method });

        var first = registry.ResolveCall(
            method.Id, method.Version, method.Input, "workspace", requireAsync: true);
        var second = registry.ResolveCall(
            method.Id, method.Version, method.Input, "workspace", requireAsync: true);

        Assert.Same(first, second);
    }

    [Theory]
    [InlineData("0.0.0")]
    [InlineData("1.2.3")]
    [InlineData("10.20.300")]
    [InlineData("1.0.0-alpha")]
    [InlineData("1.0.0-alpha.1")]
    [InlineData("1.0.0+build.5")]
    [InlineData("1.0.0-alpha.1+build.5")]
    public void Registry_accepts_valid_semver_versions(string version)
    {
        var feature = Feature("crm.leads.versioned", version: version);
        var registry = FeatureMethodRegistry.Build(new[] { feature }, Array.Empty<CallableDescriptor>());

        Assert.Equal(version, registry.Resolve(
            feature.Id, version, feature.Input, feature.Output, feature.Scope, requireAsync: true).Version);
    }

    [Theory]
    [InlineData("latest")]
    [InlineData("1.0")]
    [InlineData("01.0.0")]
    [InlineData("1.0.0-")]
    [InlineData("1.0.0-01")]
    [InlineData("1.0.0-alpha..1")]
    [InlineData("1.0.0+build..5")]
    public void Registry_rejects_invalid_semver_versions(string version)
    {
        var feature = Feature("crm.leads.invalid-version", version: version);

        Assert.Throws<InvalidOperationException>(() =>
            FeatureMethodRegistry.Build(new[] { feature }, Array.Empty<CallableDescriptor>()));
    }

    [Fact]
    public void Invalid_descriptors_and_duplicate_parameter_names_fail_closed()
    {
        var duplicateInputs = Feature("crm.leads.list") with
        {
            Input = new[] { LeadId(), LeadId() }
        };

        Assert.Throws<InvalidOperationException>(() =>
            FeatureMethodRegistry.Build(new[] { duplicateInputs }, Array.Empty<CallableDescriptor>()));

        var invalidVersion = Feature("crm.leads.list", version: "latest");
        Assert.Throws<InvalidOperationException>(() =>
            FeatureMethodRegistry.Build(new[] { invalidVersion }, Array.Empty<CallableDescriptor>()));
    }
}
