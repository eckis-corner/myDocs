using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyDocs.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class TaxYear : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "tax_category",
                table: "documents",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tax_year",
                table: "documents",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_documents_tax_year",
                table: "documents",
                column: "tax_year",
                filter: "tax_year IS NOT NULL");

            // Suchtext neu berechnen (180): Dokumente mit Dokumentart und Steuerkategorie, Einträge mit Ja/Nein-Feldern.
            migrationBuilder.Sql("UPDATE documents SET search_text = NULL;");
            migrationBuilder.Sql("UPDATE objects SET search_text = NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_documents_tax_year",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "tax_category",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "tax_year",
                table: "documents");
        }
    }
}
