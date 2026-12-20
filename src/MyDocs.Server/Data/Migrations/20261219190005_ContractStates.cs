using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyDocs.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class ContractStates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Verträge & Abos haben nur noch vier Zustände (309): archivierte sind beendet, mit dem Datum aus dem Verlauf.
            migrationBuilder.Sql("""
                UPDATE objects o SET
                    lifecycle_state = 'ended',
                    lifecycle_date = COALESCE(o.lifecycle_date, (
                        SELECT h.old_value::date FROM object_history h
                        WHERE h.object_id = o.id AND h.field = 'lifecycleDate' AND h.new_value IS NULL AND h.old_value ~ '^\d{4}-\d{2}-\d{2}$'
                        ORDER BY h.at DESC LIMIT 1))
                WHERE o.type_key = 'contract' AND o.lifecycle_state = 'archived';
                UPDATE objects SET lifecycle_state = 'active' WHERE type_key = 'contract' AND lifecycle_state = 'draft';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // „beendet“ gab es vorher auch; welche archiviert waren, steht nicht mehr da.
        }
    }
}
