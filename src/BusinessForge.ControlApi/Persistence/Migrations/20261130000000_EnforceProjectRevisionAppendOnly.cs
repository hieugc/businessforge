using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BusinessForge.ControlApi.Persistence.Migrations;

[DbContext(typeof(MetadataDbContext))]
[Migration("20261130000000_EnforceProjectRevisionAppendOnly")]
public sealed class EnforceProjectRevisionAppendOnly : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION prevent_project_revision_mutation()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
                RAISE EXCEPTION 'project_revisions is append-only'
                    USING ERRCODE = '55000';
            END;
            $$;

            CREATE TRIGGER TR_project_revisions_append_only
            BEFORE UPDATE OR DELETE ON project_revisions
            FOR EACH ROW
            EXECUTE FUNCTION prevent_project_revision_mutation();

            CREATE TRIGGER TR_project_revisions_no_truncate
            BEFORE TRUNCATE ON project_revisions
            FOR EACH STATEMENT
            EXECUTE FUNCTION prevent_project_revision_mutation();
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS TR_project_revisions_no_truncate ON project_revisions;
            DROP TRIGGER IF EXISTS TR_project_revisions_append_only ON project_revisions;
            DROP FUNCTION IF EXISTS prevent_project_revision_mutation();
            """);
    }
}
