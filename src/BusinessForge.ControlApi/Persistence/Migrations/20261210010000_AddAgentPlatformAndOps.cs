using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BusinessForge.ControlApi.Persistence.Migrations;

[DbContext(typeof(MetadataDbContext))]
[Migration("20261210010000_AddAgentPlatformAndOps")]
public sealed class AddAgentPlatformAndOps : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "specification_tasks",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                requirement_summary = table.Column<string>(type: "text", nullable: false),
                status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                assigned_agent_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                loaded_skills_json = table.Column<string>(type: "text", nullable: false),
                research_notes = table.Column<string>(type: "text", nullable: false),
                architecture_candidates_json = table.Column<string>(type: "text", nullable: false),
                prototype_summary_json = table.Column<string>(type: "text", nullable: false),
                spec_content = table.Column<string>(type: "text", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false),
                validation_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                reviewer_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                review_decision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                review_notes = table.Column<string>(type: "text", nullable: true),
                execution_plan_json = table.Column<string>(type: "text", nullable: false),
                approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_specification_tasks", x => x.id));
        migrationBuilder.CreateIndex("IX_specification_tasks_workspace_id_project_id_status", "specification_tasks", new[] { "workspace_id", "project_id", "status" });

        migrationBuilder.CreateTable(
            name: "implementation_tasks",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                spec_task_id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                depends_on_json = table.Column<string>(type: "text", nullable: false),
                assigned_agent_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                worktree_path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                changed_files_json = table.Column<string>(type: "text", nullable: false),
                test_summary_json = table.Column<string>(type: "text", nullable: false),
                code_review_notes = table.Column<string>(type: "text", nullable: false),
                acceptance_evidence_json = table.Column<string>(type: "text", nullable: false),
                retry_count = table.Column<int>(type: "integer", nullable: false),
                checkpoint_json = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_implementation_tasks", x => x.id);
                table.ForeignKey("FK_implementation_tasks_specification_tasks_spec_task_id", x => x.spec_task_id, "specification_tasks", "id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_implementation_tasks_workspace_id_spec_task_id", "implementation_tasks", new[] { "workspace_id", "spec_task_id" });

        migrationBuilder.CreateTable(
            name: "agent_records",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                agent_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                role = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                current_workflow = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                current_task_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                loaded_skills_json = table.Column<string>(type: "text", nullable: false),
                available_tools_json = table.Column<string>(type: "text", nullable: false),
                context_tokens_used = table.Column<int>(type: "integer", nullable: false),
                context_token_budget = table.Column<int>(type: "integer", nullable: false),
                current_checkpoint = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                last_completed_action = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                current_blocker = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                next_action = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_agent_records", x => x.id));
        migrationBuilder.CreateIndex("IX_agent_records_workspace_id_agent_key", "agent_records", new[] { "workspace_id", "agent_key" }, unique: true);

        migrationBuilder.CreateTable(
            name: "evaluation_models",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                provider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                display_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                tier = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                input_cost_per_1k = table.Column<decimal>(type: "numeric(12,6)", nullable: false),
                output_cost_per_1k = table.Column<decimal>(type: "numeric(12,6)", nullable: false),
                max_context_tokens = table.Column<int>(type: "integer", nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_evaluation_models", x => x.id));
        migrationBuilder.CreateIndex("IX_evaluation_models_workspace_id_model_id", "evaluation_models", new[] { "workspace_id", "model_id" }, unique: true);

        migrationBuilder.CreateTable(
            name: "benchmark_scenarios",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description = table.Column<string>(type: "text", nullable: false),
                input_requirement = table.Column<string>(type: "text", nullable: false),
                approved_spec_ref = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                expected_checks_json = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_benchmark_scenarios", x => x.id));
        migrationBuilder.CreateIndex("IX_benchmark_scenarios_workspace_id_code", "benchmark_scenarios", new[] { "workspace_id", "code" }, unique: true);

        migrationBuilder.CreateTable(
            name: "evaluation_runs",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                skill_mode = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                loaded_skills_json = table.Column<string>(type: "text", nullable: false),
                worktree_id = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                dimension_scores_json = table.Column<string>(type: "text", nullable: false),
                weighted_score = table.Column<double>(type: "double precision", nullable: false),
                accepted = table.Column<bool>(type: "boolean", nullable: false),
                critical_failure = table.Column<bool>(type: "boolean", nullable: false),
                prompt_tokens = table.Column<int>(type: "integer", nullable: false),
                completion_tokens = table.Column<int>(type: "integer", nullable: false),
                token_source = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                estimated_cost_usd = table.Column<decimal>(type: "numeric(12,6)", nullable: false),
                duration_ms = table.Column<long>(type: "bigint", nullable: false),
                retry_count = table.Column<int>(type: "integer", nullable: false),
                regression_count = table.Column<int>(type: "integer", nullable: false),
                evidence_json = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_evaluation_runs", x => x.id);
                table.ForeignKey("FK_evaluation_runs_benchmark_scenarios_scenario_id", x => x.scenario_id, "benchmark_scenarios", "id", onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_evaluation_runs_workspace_id_scenario_id_model_id", "evaluation_runs", new[] { "workspace_id", "scenario_id", "model_id" });

        migrationBuilder.CreateTable(
            name: "agent_execution_events",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                agent_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                task_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                workflow_kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                event_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                summary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                tool_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                duration_ms = table.Column<long>(type: "bigint", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_agent_execution_events", x => x.id));
        migrationBuilder.CreateIndex("IX_agent_execution_events_workspace_id_created_at", "agent_execution_events", new[] { "workspace_id", "created_at" });

        migrationBuilder.CreateTable(
            name: "workflow_checkpoints",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                task_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                agent_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                workflow_stage = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                revision_sha = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                decisions_json = table.Column<string>(type: "text", nullable: false),
                artifacts_json = table.Column<string>(type: "text", nullable: false),
                resumed = table.Column<bool>(type: "boolean", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_workflow_checkpoints", x => x.id));
        migrationBuilder.CreateIndex("IX_workflow_checkpoints_workspace_id_task_id_created_at", "workflow_checkpoints", new[] { "workspace_id", "task_id", "created_at" });

        migrationBuilder.CreateTable(
            name: "tool_permission_policies",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                tool_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                allowed_roles_json = table.Column<string>(type: "text", nullable: false),
                requires_worktree_isolation = table.Column<bool>(type: "boolean", nullable: false),
                rate_limit_per_minute = table.Column<int>(type: "integer", nullable: false),
                enabled = table.Column<bool>(type: "boolean", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_tool_permission_policies", x => x.id));
        migrationBuilder.CreateIndex("IX_tool_permission_policies_workspace_id_tool_name", "tool_permission_policies", new[] { "workspace_id", "tool_name" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("tool_permission_policies");
        migrationBuilder.DropTable("workflow_checkpoints");
        migrationBuilder.DropTable("agent_execution_events");
        migrationBuilder.DropTable("evaluation_runs");
        migrationBuilder.DropTable("benchmark_scenarios");
        migrationBuilder.DropTable("evaluation_models");
        migrationBuilder.DropTable("agent_records");
        migrationBuilder.DropTable("implementation_tasks");
        migrationBuilder.DropTable("specification_tasks");
    }
}
