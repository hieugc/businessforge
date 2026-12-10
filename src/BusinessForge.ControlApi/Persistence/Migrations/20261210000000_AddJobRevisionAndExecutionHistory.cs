using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BusinessForge.ControlApi.Persistence.Migrations;

[DbContext(typeof(MetadataDbContext))]
[Migration("20261210000000_AddJobRevisionAndExecutionHistory")]
public sealed class AddJobRevisionAndExecutionHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "revision_id",
            table: "generation_jobs",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_generation_jobs_revision_id",
            table: "generation_jobs",
            column: "revision_id");

        migrationBuilder.AddForeignKey(
            name: "FK_generation_jobs_project_revisions_revision_id",
            table: "generation_jobs",
            column: "revision_id",
            principalTable: "project_revisions",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.CreateTable(
            name: "generation_job_executions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                job_id = table.Column<Guid>(type: "uuid", nullable: false),
                attempt_number = table.Column<int>(type: "integer", nullable: false),
                worker_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                failure_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                failure_detail = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_generation_job_executions", item => item.id);
                table.ForeignKey(
                    name: "FK_generation_job_executions_generation_jobs_job_id",
                    column: item => item.job_id,
                    principalTable: "generation_jobs",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_generation_job_executions_job_id_attempt_number",
            table: "generation_job_executions",
            columns: new[] { "job_id", "attempt_number" },
            unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "generation_job_executions");
        migrationBuilder.DropForeignKey(name: "FK_generation_jobs_project_revisions_revision_id", table: "generation_jobs");
        migrationBuilder.DropIndex(name: "IX_generation_jobs_revision_id", table: "generation_jobs");
        migrationBuilder.DropColumn(name: "revision_id", table: "generation_jobs");
    }
}
