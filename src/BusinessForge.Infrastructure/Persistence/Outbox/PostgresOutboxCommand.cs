using System.Data.Common;
using System.Text.Json;
using BusinessForge.Application.Abstractions;
using BusinessForge.Application.Abstractions.Execution;

namespace BusinessForge.Infrastructure.Persistence.Outbox;

internal static class PostgresOutboxCommand
{
    internal const string EnvelopeColumns = "message_id, command_key, event_type, event_version, payload, trace_id, correlation_id";

    internal static DbCommand Create(DbConnection connection, DbTransaction? transaction, string sql,
        WorkspaceProject scope, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        Add("workspace", scope.WorkspaceId);
        Add("project", scope.ProjectId);
        foreach (var (name, value) in parameters) Add(name, value);
        return command;

        void Add(string name, object? value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
    }

    internal static OutboxEnvelope Read(DbDataReader reader, WorkspaceProject scope)
    {
        using var json = JsonDocument.Parse(reader.GetString(4));
        return new(scope, reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
            json.RootElement.Clone(), reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetString(6));
    }

    internal static void RequireScope(WorkspaceProject scope)
    {
        if (scope.WorkspaceId == Guid.Empty || !IsToken(scope.ProjectId))
            throw new ArgumentException("A trusted project scope is required.", nameof(scope));
    }

    internal static bool IsToken(string? token, int limit = 128) => token is { Length: > 0 } && token.Length <= limit &&
        token.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '.' or ':');
}
