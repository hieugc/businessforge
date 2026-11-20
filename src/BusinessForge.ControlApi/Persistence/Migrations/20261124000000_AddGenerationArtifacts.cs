using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BusinessForge.ControlApi.Persistence.Migrations;

[DbContext(typeof(MetadataDbContext))]
[Migration("20261124000000_AddGenerationArtifacts")]
public sealed class AddGenerationArtifacts : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "request_fingerprint",
            table: "generation_jobs",
            type: "character varying(64)",
            maxLength: 64,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "manifest_sha256",
            table: "generation_jobs",
            type: "character varying(64)",
            maxLength: 64,
            nullable: false,
            defaultValue: "");
        migrationBuilder.AddColumn<string>(
            name: "manifest_snapshot",
            table: "generation_jobs",
            type: "text",
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "generation_artifacts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                job_id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                relative_path = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_generation_artifacts", item => item.id);
                table.ForeignKey("FK_generation_artifacts_generation_jobs_job_id", item => item.job_id,
                    "generation_jobs", "id", onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex("IX_generation_artifacts_job_id_relative_path", "generation_artifacts",
            new[] { "job_id", "relative_path" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("generation_artifacts");
        migrationBuilder.DropColumn("request_fingerprint", "generation_jobs");
        migrationBuilder.DropColumn("manifest_sha256", "generation_jobs");
        migrationBuilder.DropColumn("manifest_snapshot", "generation_jobs");
    }
}
