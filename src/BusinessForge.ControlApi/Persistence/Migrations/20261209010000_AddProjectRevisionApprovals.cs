using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BusinessForge.ControlApi.Persistence.Migrations;

[DbContext(typeof(MetadataDbContext))]
[Migration("20261209010000_AddProjectRevisionApprovals")]
public sealed class AddProjectRevisionApprovals : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "project_revision_approvals",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                workspace_id = table.Column<Guid>(type: "uuid", nullable: false),
                project_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                digest = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                approved_by = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_project_revision_approvals", item => item.id);
                table.ForeignKey("FK_project_revision_approvals_revision", item => item.revision_id,
                    "project_revisions", "id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "UX_project_revision_approvals_scope_revision",
            table: "project_revision_approvals",
            columns: new[] { "workspace_id", "project_id", "revision_id" },
            unique: true);
        migrationBuilder.CreateIndex(
            name: "IX_project_revision_approvals_revision_id",
            table: "project_revision_approvals",
            column: "revision_id");
        migrationBuilder.Sql("""
            CREATE FUNCTION project_revision_approval_append_only() RETURNS trigger
            LANGUAGE plpgsql AS $$
            BEGIN
                RAISE EXCEPTION 'Revision approval history is append-only' USING ERRCODE = '55000';
            END;
            $$;
            CREATE TRIGGER project_revision_approval_keep_rows
            BEFORE UPDATE OR DELETE OR TRUNCATE ON project_revision_approvals
            FOR EACH STATEMENT EXECUTE FUNCTION project_revision_approval_append_only();
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("project_revision_approvals");
        migrationBuilder.Sql("DROP FUNCTION project_revision_approval_append_only()");
    }
}
