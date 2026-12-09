using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BusinessForge.ControlApi.Persistence.Migrations;

[DbContext(typeof(MetadataDbContext))]
[Migration("20261209000000_PinGenerationOptions")]
public sealed class PinGenerationOptions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("generation_options_snapshot", "generation_jobs", type: "text", nullable: true);
        migrationBuilder.AddColumn<string>("generation_options_sha256", "generation_jobs",
            type: "character varying(64)", maxLength: 64, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("generation_options_snapshot", "generation_jobs");
        migrationBuilder.DropColumn("generation_options_sha256", "generation_jobs");
    }
}
