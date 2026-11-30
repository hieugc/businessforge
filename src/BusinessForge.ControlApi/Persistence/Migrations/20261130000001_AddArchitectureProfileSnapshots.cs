using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BusinessForge.ControlApi.Persistence.Migrations;

[DbContext(typeof(MetadataDbContext))]
[Migration("20261130000001_AddArchitectureProfileSnapshots")]
public sealed class AddArchitectureProfileSnapshots : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("architecture_profile_id", "generation_jobs",
            type: "character varying(100)", maxLength: 100, nullable: true);
        migrationBuilder.AddColumn<string>("architecture_profile_version", "generation_jobs",
            type: "character varying(50)", maxLength: 50, nullable: true);
        migrationBuilder.AddColumn<string>("architecture_profile_snapshot", "generation_jobs",
            type: "text", nullable: true);
        migrationBuilder.AddColumn<string>("architecture_profile_sha256", "generation_jobs",
            type: "character varying(64)", maxLength: 64, nullable: true);
        migrationBuilder.AddColumn<string>("toolchain_snapshot", "generation_jobs",
            type: "text", nullable: true);
        migrationBuilder.AddColumn<string>("toolchain_sha256", "generation_jobs",
            type: "character varying(64)", maxLength: 64, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("architecture_profile_id", "generation_jobs");
        migrationBuilder.DropColumn("architecture_profile_version", "generation_jobs");
        migrationBuilder.DropColumn("architecture_profile_snapshot", "generation_jobs");
        migrationBuilder.DropColumn("architecture_profile_sha256", "generation_jobs");
        migrationBuilder.DropColumn("toolchain_snapshot", "generation_jobs");
        migrationBuilder.DropColumn("toolchain_sha256", "generation_jobs");
    }
}
