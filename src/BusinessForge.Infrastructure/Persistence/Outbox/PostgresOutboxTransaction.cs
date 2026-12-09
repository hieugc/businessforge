using System.Data.Common;
using System.Text;
using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;
using static BusinessForge.Infrastructure.Persistence.Outbox.PostgresOutboxCommand;

namespace BusinessForge.Infrastructure.Persistence.Outbox;

/// <summary>Uses the producer or consumer's open transaction and leaves commit ownership with the caller.</summary>
public sealed class PostgresOutboxTransaction : IOutboxWriter, IInbox
{
    private readonly DbTransaction _transaction;
    private readonly WorkspaceProject _scope;

    public PostgresOutboxTransaction(DbTransaction transaction, WorkspaceProject authorizedScope)
    {
        RequireScope(authorizedScope);
        _transaction = transaction;
        _scope = authorizedScope;
    }

    public async Task<AppendOutcome> AppendAsync(OutboxEnvelope message, CancellationToken cancellationToken)
    {
        if (message.Scope != _scope || message.MessageId == Guid.Empty || !IsToken(message.CommandKey, 200) ||
            !IsToken(message.EventType) || !IsToken(message.EventVersion) || !IsToken(message.TraceId) ||
            (message.CorrelationId is { } correlation && !IsToken(correlation)) ||
            message.Payload.ValueKind != JsonValueKind.Object || !HasUniqueKeys(message.Payload, depth: 0))
            throw new ArgumentException("The outbox envelope is invalid for the current scope.", nameof(message));

        var payload = message.Payload.GetRawText();
        if (Encoding.UTF8.GetByteCount(payload) > 64 * 1024)
            throw new ArgumentException("The outbox payload exceeds 64 KiB.", nameof(message));

        await using (var command = InTransaction("""
            INSERT INTO bf_execution_outbox (workspace_id, project_id, message_id, command_key, event_type,
                event_version, payload, trace_id, correlation_id)
            VALUES (@workspace, @project, @id, @command, @type, @version, CAST(@payload AS jsonb), @trace,
                CAST(@correlation AS varchar))
            ON CONFLICT DO NOTHING
            RETURNING message_id
            """, ("id", message.MessageId), ("command", message.CommandKey), ("type", message.EventType),
            ("version", message.EventVersion), ("payload", payload), ("trace", message.TraceId), ("correlation", message.CorrelationId)))
        {
            if (await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) is Guid inserted)
                return new(AppendDisposition.Appended, inserted);
        }

        // Under PostgreSQL Read Committed this statement also sees a competing insert that just committed.
        await using var lookup = InTransaction($"""
            SELECT {EnvelopeColumns} FROM bf_execution_outbox WHERE workspace_id = @workspace AND project_id = @project
                AND (command_key = @command OR message_id = @id)
            """, ("command", message.CommandKey), ("id", message.MessageId));
        await using var reader = await lookup.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        if (!await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            throw new InvalidOperationException("The conflicting outbox row is unavailable in this transaction.");
        var stored = Read(reader, _scope);
        if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false) ||
            stored.CommandKey != message.CommandKey || stored.EventType != message.EventType ||
            stored.EventVersion != message.EventVersion || stored.CorrelationId != message.CorrelationId ||
            !JsonElement.DeepEquals(stored.Payload, message.Payload))
            return new(AppendDisposition.Conflict, message.MessageId);

        return new(AppendDisposition.AlreadyExists, stored.MessageId);
    }

    public async Task<bool> TryRecordAsync(WorkspaceProject scope, Guid messageId, string consumerId,
        CancellationToken cancellationToken)
    {
        if (scope != _scope || messageId == Guid.Empty || !IsToken(consumerId))
            throw new ArgumentException("The inbox receipt is invalid for the current scope.");

        await using var command = InTransaction("""
            INSERT INTO bf_execution_inbox (workspace_id, project_id, consumer_id, message_id)
            VALUES (@workspace, @project, @consumer, @id) ON CONFLICT DO NOTHING
            """, ("consumer", consumerId), ("id", messageId));
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false) == 1;
    }

    private DbCommand InTransaction(string sql, params (string Name, object? Value)[] parameters) => Create(
        _transaction.Connection ?? throw new InvalidOperationException("An active PostgreSQL transaction is required."),
        _transaction, sql, _scope, parameters);

    private static bool HasUniqueKeys(JsonElement value, int depth)
    {
        if (depth > 16) return false;
        if (value.ValueKind == JsonValueKind.Array)
            return value.EnumerateArray().All(item => HasUniqueKeys(item, depth + 1));
        if (value.ValueKind != JsonValueKind.Object) return true;
        var names = new HashSet<string>(StringComparer.Ordinal);
        return value.EnumerateObject().All(item => names.Add(item.Name) && HasUniqueKeys(item.Value, depth + 1));
    }
}
