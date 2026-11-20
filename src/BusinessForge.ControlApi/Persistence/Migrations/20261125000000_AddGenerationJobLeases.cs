using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BusinessForge.ControlApi.Persistence.Migrations;

[DbContext(typeof(MetadataDbContext))]
[Migration("20261125000000_AddGenerationJobLeases")]
public sealed class AddGenerationJobLeases : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "lease_expires_at",
            table: "generation_jobs",
            type: "timestamp with time zone",
            nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "failure_code",
            table: "generation_jobs",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "failure_detail",
            table: "generation_jobs",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);
        migrationBuilder.CreateIndex(
            name: "IX_generation_jobs_status_lease_expires_at",
            table: "generation_jobs",
            columns: new[] { "status", "lease_expires_at" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex("IX_generation_jobs_status_lease_expires_at", "generation_jobs");
        migrationBuilder.DropColumn("lease_expires_at", "generation_jobs");
        migrationBuilder.DropColumn("failure_code", "generation_jobs");
        migrationBuilder.DropColumn("failure_detail", "generation_jobs");
    }
}
