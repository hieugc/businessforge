using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusinessForge.ControlApi.Persistence.Scheduling.Migrations
{
    /// <inheritdoc />
    public partial class AddDomainJobScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "domain_schedule_cursors",
                columns: table => new
                {
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectId = table.Column<string>(type: "text", nullable: false),
                    ScheduleId = table.Column<string>(type: "text", nullable: false),
                    ThroughUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_domain_schedule_cursors", x => new { x.WorkspaceId, x.ProjectId, x.ScheduleId });
                });

            migrationBuilder.CreateTable(
                name: "domain_scheduled_jobs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProjectId = table.Column<string>(type: "text", nullable: false),
                    ScheduleId = table.Column<string>(type: "text", nullable: false),
                    OccurrenceUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DueAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Attempt = table.Column<int>(type: "integer", nullable: false),
                    Fence = table.Column<long>(type: "bigint", nullable: false),
                    LeaseUntilUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Worker = table.Column<string>(type: "text", nullable: true),
                    OutcomeCode = table.Column<string>(type: "text", nullable: true),
                    HandlerId = table.Column<string>(type: "text", nullable: false),
                    HandlerVersion = table.Column<string>(type: "text", nullable: false),
                    RevisionDigest = table.Column<string>(type: "text", nullable: false),
                    PayloadJson = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_domain_scheduled_jobs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_domain_scheduled_jobs_WorkspaceId_ProjectId_ScheduleId_Occu~",
                table: "domain_scheduled_jobs",
                columns: new[] { "WorkspaceId", "ProjectId", "ScheduleId", "OccurrenceUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_domain_scheduled_jobs_WorkspaceId_ProjectId_Status_DueAtUtc",
                table: "domain_scheduled_jobs",
                columns: new[] { "WorkspaceId", "ProjectId", "Status", "DueAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "domain_schedule_cursors");

            migrationBuilder.DropTable(
                name: "domain_scheduled_jobs");
        }
    }
}
