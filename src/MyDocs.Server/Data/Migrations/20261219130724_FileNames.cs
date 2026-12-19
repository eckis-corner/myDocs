using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyDocs.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class FileNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "file_name",
                table: "webdav_sessions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "original_name",
                table: "document_versions",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            // Bis jetzt stand in file_name der Name vom Hochladen. Den internen bildet der erste Start neu (299).
            migrationBuilder.Sql("UPDATE document_versions SET original_name = file_name;");
            // Offene Adressen zum Bearbeiten in Office behalten ihren Namen.
            migrationBuilder.Sql("""
                UPDATE webdav_sessions s SET file_name = v.file_name
                FROM document_versions v
                WHERE v.document_id = s.document_id
                  AND v.number = (SELECT MAX(number) FROM document_versions WHERE document_id = s.document_id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE document_versions SET file_name = original_name WHERE original_name IS NOT NULL;");
            migrationBuilder.Sql("DELETE FROM system_settings WHERE key = 'documents:file-names';");

            migrationBuilder.DropColumn(
                name: "file_name",
                table: "webdav_sessions");

            migrationBuilder.DropColumn(
                name: "original_name",
                table: "document_versions");
        }
    }
}
