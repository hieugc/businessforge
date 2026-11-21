using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BusinessForge.ControlApi.Persistence.Migrations;

[DbContext(typeof(MetadataDbContext))]
[Migration("20261126000000_AddProjectRevisions")]
public sealed class AddProjectRevisions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "project_revisions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                parent_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                base_revision_key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                canonical_snapshot = table.Column<string>(type: "text", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_project_revisions", item => item.id));

        migrationBuilder.CreateIndex(
            name: "UX_project_revisions_workspace_project_base",
            table: "project_revisions",
            columns: new[] { "workspace_id", "project_id", "base_revision_key" },
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_project_revisions_workspace_project_created_at",
            table: "project_revisions",
            columns: new[] { "workspace_id", "project_id", "created_at" });
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("project_revisions");
}
