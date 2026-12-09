using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;

namespace BusinessForge.Application.Features.Execution;

/// <summary>Binds one explicit, versioned service contract without resolving types from input.</summary>
public sealed class ExtensionBindingValidator : IExtensionBindingValidator
{
    public ContractResult<ExtensionBinding> Resolve(
        ExtensionSlot slot, IReadOnlyList<ExtensionRegistration> registrations)
    {
        if (!IsToken(slot.Id) || !IsToken(slot.Version) || !IsToken(slot.ServiceKey) ||
            slot.Scope is not ("global" or "workspace" or "owner") ||
            !Enum.IsDefined(slot.Kind) || !Enum.IsDefined(slot.RequiredLifetime) ||
            !IsSignature(slot.Signature))
            return Failure(ContractStatus.Rejected, "EXTENSION_SLOT_INVALID", "The extension slot contract is invalid.");
        if (slot.Scope != "global" && slot.RequiredLifetime == ExtensionLifetime.Singleton)
            return Failure(ContractStatus.Rejected, "EXTENSION_SCOPE_LIFETIME", "A tenant-scoped extension cannot be a singleton.");

        var candidates = registrations.Where(item => item.SlotId == slot.Id && item.SlotVersion == slot.Version)
            .Take(2).ToArray();
        if (candidates.Length == 0)
            return Failure(ContractStatus.NotFound, "EXTENSION_REGISTRATION_MISSING", "No registration matches the slot version.");
        if (candidates.Length > 1)
            return Failure(ContractStatus.Conflict, "EXTENSION_REGISTRATION_DUPLICATE", "The exclusive slot has multiple registrations.");

        var selected = candidates[0];
        if (!IsToken(selected.ImplementationId) ||
            selected.Kind != slot.Kind || selected.ServiceKey != slot.ServiceKey ||
            selected.Scope != slot.Scope || selected.Lifetime != slot.RequiredLifetime)
            return Failure(ContractStatus.Rejected, "EXTENSION_REGISTRATION_MISMATCH", "The key, kind, scope or lifetime differs from the slot.");
        if (!IsSignature(selected.Signature) ||
            selected.Signature.InputTypes.Count != slot.Signature.InputTypes.Count ||
            selected.Signature.InputTypes.Any(item =>
                !slot.Signature.InputTypes.Any(expected => expected.Key == item.Key && expected.Value == item.Value)) ||
            selected.Signature.OutputType != slot.Signature.OutputType)
            return Failure(ContractStatus.Rejected, "EXTENSION_SIGNATURE_MISMATCH", "The typed input or output signature differs from the slot.");

        return new(ContractStatus.Success, new(slot, selected), []);
    }

    private static bool IsToken(string? value) => value is { Length: > 0 and <= 128 } &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-' or ':');

    private static bool IsSignature(ExtensionSignature? signature) => signature is { InputTypes: { Count: <= 64 } } &&
        signature.InputTypes.All(input => IsToken(input.Key) && IsToken(input.Value)) && IsToken(signature.OutputType);

    private static ContractResult<ExtensionBinding> Failure(ContractStatus status, string code, string description) =>
        new(status, null, [new(code, description)]);
}

/// <summary>Invokes a pre-registered typed implementation in an explicitly bound project scope.</summary>
public sealed class ScopedExtensionInvoker<TInput, TOutput>(
    WorkspaceProject authorizedProject, IExtensionBindingValidator validator,
    IReadOnlyDictionary<string, IExtensionHandler<TInput, TOutput>> implementations)
{
    public async Task<ContractResult<TOutput>> InvokeAsync(ExtensionSlot slot,
        IReadOnlyList<ExtensionRegistration> registrations, TInput input, InvocationScope scope,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (authorizedProject.WorkspaceId == Guid.Empty || scope.Project != authorizedProject ||
            string.IsNullOrWhiteSpace(scope.ActorId) || string.IsNullOrWhiteSpace(scope.TraceId))
            return new(ContractStatus.Forbidden, default, [new("EXTENSION_SCOPE_FORBIDDEN", "The invocation is outside the authorized project.")]);

        var bound = validator.Resolve(slot, registrations);
        if (bound.Status != ContractStatus.Success || bound.Value is null)
            return new(bound.Status, default, bound.Diagnostics);
        if (!implementations.TryGetValue(bound.Value.Registration.ImplementationId, out var implementation))
            return new(ContractStatus.Unavailable, default, [new("EXTENSION_IMPLEMENTATION_UNAVAILABLE", "The typed implementation was not installed.")]);

        // The dictionary is supplied by the caller's trusted scope, not by the manifest.
        cancellationToken.ThrowIfCancellationRequested();
        return await implementation.InvokeAsync(input, scope, cancellationToken);
    }
}
