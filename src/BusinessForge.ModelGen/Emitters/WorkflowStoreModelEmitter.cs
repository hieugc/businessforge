using System.Text;

internal sealed record WorkflowStoreShape(
    string WorkflowId, string Name, string Entity, string Key, string State,
    string StatusType, bool Guarded, string VersionProperty);

/// <summary>Derives optional PostgreSQL workflow storage only from the bound Business IR.</summary>
internal static class WorkflowStoreModelEmitter
{
    private const string VersionProperty = "BusinessForgeWorkflowVersion";
    private const string Table = "__BusinessForgeWorkflowTransitions";

    internal static WorkflowStoreShape[] Select(BusinessIr ir) =>
        ir.Workflows.OrderBy(workflow => workflow.Id, StringComparer.Ordinal).Select(workflow =>
        {
            var entity = ir.Entities.Single(item => item.Name == workflow.EntityId);
            var pk = entity.Fields.Single(item => item.Name == entity.PrimaryKey);
            var field = entity.Fields.Single(item => item.Name == workflow.StateField);
            return pk.Type == "uuid" && field.Required && field.Type == workflow.StatusType
                ? new WorkflowStoreShape(workflow.Id, workflow.Name, entity.Name, pk.Name, field.Name,
                    workflow.StatusType, workflow.Transitions.Any(item => item.GuardIds.Count != 0), VersionProperty)
                : null;
        }).OfType<WorkflowStoreShape>().ToArray();

    internal static void AppendConfiguration(StringBuilder source, string prefix, IReadOnlyList<WorkflowStoreShape> shapes)
    {
        if (shapes.Count == 0) return;

        // PostgreSQL supplies xmin; no application-managed version column is introduced.
        foreach (var entity in shapes.Select(shape => shape.Entity).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            source.AppendLine($"        modelBuilder.Entity<{prefix}{entity}>().Property<uint>(\"{VersionProperty}\").HasColumnName(\"xmin\").HasColumnType(\"xid\").IsRowVersion();");
        source.AppendLine($"        modelBuilder.Entity<{prefix}WorkflowTransitionRecord>(record =>");
        source.AppendLine("        {");
        source.AppendLine($"            record.ToTable(\"{Table}\");");
        source.AppendLine("            record.HasKey(item => item.Id);");
        source.AppendLine("            record.HasIndex(item => new { item.WorkspaceId, item.EntityId, item.WorkflowId });");
        source.AppendLine("        });");
    }

    internal static void AppendRecord(StringBuilder source, string prefix, IReadOnlyList<WorkflowStoreShape> shapes)
    {
        if (shapes.Count == 0) return;
        source.AppendLine($$"""
            public sealed class {{prefix}}WorkflowTransitionRecord
            {
                public System.Guid Id { get; set; }
                public System.Guid WorkspaceId { get; set; }
                public System.Guid ActorId { get; set; }
                public System.Guid EntityId { get; set; }
                public required string WorkflowId { get; set; }
                public required string Trigger { get; set; }
                public required string PreviousState { get; set; }
                public required string CurrentState { get; set; }
                public uint PreviousVersion { get; set; }
                public uint CurrentVersion { get; set; }
                public System.DateTimeOffset RecordedAt { get; set; }
            }
            """);
    }
}
