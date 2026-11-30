using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyDocs.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class DocumentNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "document_numbers");

            migrationBuilder.AddColumn<long>(
                name: "number",
                table: "documents",
                type: "bigint",
                nullable: false,
                defaultValueSql: "nextval('document_numbers')");

            // Bestehende Dokumente nach dem Anlagedatum nummerieren, gelöschte im Papierkorb eingeschlossen (234).
            migrationBuilder.Sql("""
                UPDATE documents AS d SET number = r.n
                FROM (SELECT id, row_number() OVER (ORDER BY created_at, id) AS n FROM documents) AS r
                WHERE d.id = r.id;
                SELECT setval('document_numbers', COALESCE((SELECT MAX(number) FROM documents), 0) + 1, false);
                """);

            migrationBuilder.CreateIndex(
                name: "ix_documents_number",
                table: "documents",
                column: "number",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_documents_number",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "number",
                table: "documents");

            migrationBuilder.DropSequence(
                name: "document_numbers");
        }
    }
}
