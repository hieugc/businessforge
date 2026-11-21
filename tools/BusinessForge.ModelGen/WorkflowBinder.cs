using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// Binds workflow state machines to finite status contracts and feature trigger IDs.
/// Compilation is pure; cycles are permitted because business workflows may legitimately loop.
/// </summary>
internal static class WorkflowBinder
{
    internal static WorkflowContract Bind(
        JsonElement workflow,
        IReadOnlyDictionary<string, JsonElement> entities,
        IReadOnlyDictionary<string, StatusContract> statuses,
        IReadOnlyDictionary<string, FeatureContract> features)
    {
        var id = RequiredString(workflow, "id");
        var name = RequiredString(workflow, "name");
        var entityId = RequiredString(workflow, "entityId");
        if (!entities.TryGetValue(entityId, out var entity))
            throw new InvalidOperationException($"{id}: Unknown workflow entity: {entityId}");

        var statusType = RequiredString(workflow, "statusType");
        if (!statuses.TryGetValue(statusType, out var status) || status.Kind != "enum")
            throw new InvalidOperationException($"{id}: Unknown workflow status type: {statusType}");

        var stateField = RequiredString(workflow, "stateField");
        var fields = entity.TryGetProperty("fields", out var fieldArray) && fieldArray.ValueKind == JsonValueKind.Array
            ? fieldArray.EnumerateArray().ToArray()
            : [];
        var field = fields.FirstOrDefault(item => OptionalString(item, "name") == stateField);
        if (field.ValueKind == JsonValueKind.Undefined)
            throw new InvalidOperationException($"{id}: Unknown workflow state field: {entityId}.{stateField}");
        if (RequiredString(field, "type") != statusType)
            throw new InvalidOperationException($"{id}: Workflow state field {entityId}.{stateField} must use status type {statusType}");

        var statesElement = RequiredArray(workflow, "states", id);
        var states = new List<WorkflowState>();
        var stateIds = new HashSet<string>(StringComparer.Ordinal);
        var statusIds = status.Values.Select(value => value.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var state in statesElement)
        {
            var stateId = RequiredString(state, "id");
            if (!stateIds.Add(stateId))
                throw new InvalidOperationException($"{id}: Duplicate workflow state: {stateId}");
            if (!statusIds.Contains(stateId))
                throw new InvalidOperationException($"{id}: Unknown workflow state: {stateId}");

            var terminal = state.TryGetProperty("terminal", out var terminalValue) &&
                terminalValue.ValueKind == JsonValueKind.True;
            var terminalErrorCode = OptionalString(state, "terminalErrorCode");
            if (terminal && string.IsNullOrWhiteSpace(terminalErrorCode))
                throw new InvalidOperationException($"{id}.{stateId}: Terminal state requires terminalErrorCode");
            if (!terminal && terminalErrorCode is not null)
                throw new InvalidOperationException($"{id}.{stateId}: Non-terminal state cannot declare terminalErrorCode");
            if (terminalErrorCode is not null)
                ValidateErrorCode(terminalErrorCode, $"{id}.{stateId}");
            states.Add(new WorkflowState(stateId, terminal, terminalErrorCode));
        }

        var initialStateId = RequiredString(workflow, "initialStateId");
        if (!stateIds.Contains(initialStateId))
            throw new InvalidOperationException($"{id}: Unknown workflow initial state: {initialStateId}");

        var transitionsElement = RequiredArray(workflow, "transitions", id);
        var transitions = new List<WorkflowTransition>();
        var transitionIds = new HashSet<string>(StringComparer.Ordinal);
        var sourceTriggers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var transition in transitionsElement)
        {
            var transitionId = RequiredString(transition, "id");
            if (!transitionIds.Add(transitionId))
                throw new InvalidOperationException($"{id}: Duplicate workflow transition: {transitionId}");

            var fromStateId = RequiredString(transition, "fromStateId");
            var toStateId = RequiredString(transition, "toStateId");
            if (!stateIds.Contains(fromStateId))
                throw new InvalidOperationException($"{id}: Unknown workflow state: {fromStateId}");
            if (!stateIds.Contains(toStateId))
                throw new InvalidOperationException($"{id}: Unknown workflow state: {toStateId}");
            if (states.Single(state => state.Id == fromStateId).Terminal)
                throw new InvalidOperationException($"{id}: Terminal state cannot declare outgoing transition: {fromStateId}");

            var triggerId = RequiredString(transition, "triggerId");
            if (!features.TryGetValue(triggerId, out var trigger))
                throw new InvalidOperationException($"{id}: Unknown workflow trigger: {triggerId}");
            if (!string.Equals(trigger.EntityId, entityId, StringComparison.Ordinal))
                throw new InvalidOperationException($"{id}: Workflow trigger {triggerId} belongs to a different entity");

            var sourceTriggerKey = fromStateId + "\u001f" + triggerId;
            if (!sourceTriggers.Add(sourceTriggerKey))
                throw new InvalidOperationException($"{id}: Ambiguous workflow transitions for state '{fromStateId}' and trigger '{triggerId}'");

            var guards = ReadStringArray(transition, "guardIds", id);
            foreach (var guardId in guards)
            {
                if (!features.TryGetValue(guardId, out var guard))
                    throw new InvalidOperationException($"{id}: Unknown workflow guard: {guardId}");
                if (!string.Equals(guard.EntityId, entityId, StringComparison.Ordinal))
                    throw new InvalidOperationException($"{id}: Workflow guard {guardId} belongs to a different entity");
            }

            var errorCode = OptionalString(transition, "errorCode");
            if (errorCode is not null)
                ValidateErrorCode(errorCode, $"{id}.{transitionId}");
            transitions.Add(new WorkflowTransition(
                transitionId, fromStateId, toStateId, triggerId, trigger.Name, guards, errorCode));
        }

        return new WorkflowContract(
            id, name, entityId, statusType, stateField, initialStateId,
            states.OrderBy(state => state.Id, StringComparer.Ordinal).ToArray(),
            transitions.OrderBy(item => item.Id, StringComparer.Ordinal).ToArray());
    }

    internal static WorkflowTransitionPreview AllowedTransitions(WorkflowContract contract, string stateId)
    {
        var state = contract.States.SingleOrDefault(item => item.Id == stateId);
        if (state is null)
            throw new InvalidOperationException($"{contract.Id}: Unknown workflow state: {stateId}");
        if (state.Terminal)
            return new WorkflowTransitionPreview(contract.Id, stateId, [], state.TerminalErrorCode);

        var transitions = contract.Transitions
            .Where(item => item.FromStateId == stateId)
            .OrderBy(item => item.Id, StringComparer.Ordinal)
            .ToArray();
        return new WorkflowTransitionPreview(contract.Id, stateId, transitions, null);
    }

    private static string[] ReadStringArray(JsonElement element, string property, string context)
    {
        if (!element.TryGetProperty(property, out var value))
            return [];
        if (value.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{context}: {property} must be an array");
        var items = value.EnumerateArray().Select(item =>
            item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString())
                ? item.GetString()!
                : throw new InvalidOperationException($"{context}: {property} values must be non-empty strings")).ToArray();
        if (items.Distinct(StringComparer.Ordinal).Count() != items.Length)
            throw new InvalidOperationException($"{context}: duplicate {property} reference");
        return items;
    }

    private static JsonElement[] RequiredArray(JsonElement element, string property, string context)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"{context}: {property} must be an array");
        return value.EnumerateArray().ToArray();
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

    private static void ValidateErrorCode(string errorCode, string context)
    {
        if (!Regex.IsMatch(errorCode, @"^[A-Z][A-Z0-9_]*$", RegexOptions.CultureInvariant))
            throw new InvalidOperationException($"{context}: Invalid workflow error code: {errorCode}");
    }
}

internal sealed record WorkflowState(string Id, bool Terminal, string? TerminalErrorCode);

internal sealed record WorkflowTransition(
    string Id,
    string FromStateId,
    string ToStateId,
    string TriggerId,
    string TriggerName,
    IReadOnlyList<string> GuardIds,
    string? ErrorCode);

internal sealed record WorkflowContract(
    string Id,
    string Name,
    string EntityId,
    string StatusType,
    string StateField,
    string InitialStateId,
    IReadOnlyList<WorkflowState> States,
    IReadOnlyList<WorkflowTransition> Transitions);

internal sealed record WorkflowTransitionPreview(
    string WorkflowId,
    string StateId,
    IReadOnlyList<WorkflowTransition> Transitions,
    string? ErrorCode);
