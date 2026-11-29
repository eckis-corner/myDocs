using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyDocs.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class TaxSuggestions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "suggested_tax_category",
                table: "documents",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "suggested_tax_hint",
                table: "documents",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "suggested_tax_year",
                table: "documents",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "tax_suggestion_dismissed",
                table: "documents",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_documents_suggested_tax_year",
                table: "documents",
                column: "suggested_tax_year",
                filter: "suggested_tax_year IS NOT NULL AND tax_year IS NULL AND NOT tax_suggestion_dismissed");

            // Vorschläge für alle vorhandenen Dokumente berechnen (207): beim nächsten Start mit dem Suchtext.
            migrationBuilder.Sql("UPDATE documents SET search_text = NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_documents_suggested_tax_year",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "suggested_tax_category",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "suggested_tax_hint",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "suggested_tax_year",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "tax_suggestion_dismissed",
                table: "documents");
        }
    }
}
