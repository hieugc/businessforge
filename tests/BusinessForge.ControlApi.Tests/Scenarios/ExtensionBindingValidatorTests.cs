using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using BusinessForge.Application.Features.Execution;

namespace BusinessForge.ControlApi.Tests.Scenarios;

public sealed class ExtensionBindingValidatorTests
{
    private readonly ExtensionBindingValidator _validator = new();
    private readonly WorkspaceProject _project = new(Guid.NewGuid(), "crm");
    private static readonly ExtensionSignature Signature = new(new Dictionary<string, string> { ["id"] = "uuid", ["active"] = "bool" }, "bool");
    private static readonly ExtensionSlot Slot = new("Lead.Gate", "1.0.0", "lead.gate",
        ExtensionKind.Validator, Signature, "workspace", ExtensionLifetime.Scoped);
    private static readonly ExtensionRegistration Registration = new(Slot.Id, Slot.Version, Slot.ServiceKey,
        Slot.Kind, Signature, Slot.Scope, Slot.RequiredLifetime, "gate.one");

    [Fact]
    public void Resolves_exactly_one_versioned_registration_and_never_selects_an_alternative()
    {
        var resolved = _validator.Resolve(Slot, [Registration with { SlotVersion = "2.0.0" }, Registration]);
        Assert.Equal("gate.one", resolved.Value?.Registration.ImplementationId);
        var reordered = Registration with
        {
            Signature = new(new Dictionary<string, string> { ["active"] = "bool", ["id"] = "uuid" }, "bool")
        };
        Assert.Equal(ContractStatus.Success, _validator.Resolve(Slot, [reordered]).Status);
        Assert.Equal(ContractStatus.NotFound, _validator.Resolve(Slot, [Registration with { SlotVersion = "2.0.0" }]).Status);
        Assert.Equal(ContractStatus.Conflict, _validator.Resolve(Slot,
            [Registration, Registration with { ImplementationId = "gate.two", Scope = "global" }]).Status);
    }

    [Fact]
    public void Rejects_changed_kind_scope_lifetime_key_and_port_signature()
    {
        ExtensionRegistration[] invalid = [
            Registration with { Kind = ExtensionKind.Method }, Registration with { Scope = "owner" },
            Registration with { Lifetime = ExtensionLifetime.Singleton }, Registration with { ServiceKey = "other.key" },
            Registration with { Signature = new(new Dictionary<string, string> { ["id"] = "bool", ["active"] = "uuid" }, "bool") },
            Registration with { Signature = Signature with { OutputType = "uuid" } },
        ];
        foreach (var candidate in invalid)
            Assert.Equal(ContractStatus.Rejected, _validator.Resolve(Slot, [candidate]).Status);
        Assert.Equal("EXTENSION_SCOPE_LIFETIME", Assert.Single(_validator.Resolve(
            Slot with { RequiredLifetime = ExtensionLifetime.Singleton }, [Registration]).Diagnostics).Code);
    }

    [Fact]
    public async Task Scope_and_binding_failures_do_not_invoke_handler_and_denial_is_not_success()
    {
        var handler = new Handler();
        var invoker = new ScopedExtensionInvoker<string, bool>(_project, _validator,
            new Dictionary<string, IExtensionHandler<string, bool>> { ["gate.one"] = handler });
        var local = new InvocationScope(_project, "actor", "trace");
        var foreign = local with { Project = _project with { WorkspaceId = Guid.NewGuid() } };
        var denied = await invoker.InvokeAsync(Slot, [Registration], "sample", foreign, default);
        Assert.Equal(ContractStatus.Forbidden, denied.Status);
        var unknown = await invoker.InvokeAsync(Slot, [Registration with { ImplementationId = "missing" }], "sample", local, default);
        Assert.Equal(ContractStatus.Unavailable, unknown.Status);
        Assert.Equal(0, handler.Calls);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            invoker.InvokeAsync(Slot, [Registration], "sample", local, cancelled.Token));
        Assert.Equal(0, handler.Calls);
        var guard = await invoker.InvokeAsync(Slot, [Registration], "sample", local, default);
        Assert.Equal(ContractStatus.Rejected, guard.Status);
        Assert.Equal("BUSINESS_GUARD_DENIED", Assert.Single(guard.Diagnostics).Code);
        Assert.Equal(1, handler.Calls);
    }

    private sealed class Handler : IExtensionHandler<string, bool>
    {
        public int Calls { get; private set; }
        public Task<ContractResult<bool>> InvokeAsync(string input, InvocationScope scope, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal("sample", input);
            Assert.Equal("actor", scope.ActorId);
            return Task.FromResult(new ContractResult<bool>(ContractStatus.Rejected, false,
                [new("BUSINESS_GUARD_DENIED", "The test guard denied the request.")]));
        }
    }
}
