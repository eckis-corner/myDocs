using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyDocs.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class PersonNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "first_name",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "last_name",
                table: "users",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            // Bisherige Anzeigenamen aufteilen (245): das letzte Wort ist der Name, alles davor der Vorname.
            migrationBuilder.Sql(@"
                UPDATE users SET
                    last_name = left(regexp_replace(btrim(display_name), '^.*\s', ''), 100),
                    first_name = CASE WHEN btrim(display_name) ~ '\s' THEN left(regexp_replace(btrim(display_name), '\s+\S+$', ''), 100) END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "first_name",
                table: "users");

            migrationBuilder.DropColumn(
                name: "last_name",
                table: "users");
        }
    }
}
