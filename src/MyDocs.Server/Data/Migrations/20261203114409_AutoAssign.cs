using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyDocs.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class AutoAssign : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "analysis_pending",
                table: "documents",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "auto_assign_blocked",
                table: "documents",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "auto_assigned_at",
                table: "documents",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "auto_assigned_from",
                table: "documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "auto_assigned_rule",
                table: "documents",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_documents_auto_assigned_at",
                table: "documents",
                column: "auto_assigned_at",
                filter: "auto_assigned_at IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_documents_auto_assigned_at",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "analysis_pending",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "auto_assign_blocked",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "auto_assigned_at",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "auto_assigned_from",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "auto_assigned_rule",
                table: "documents");
        }
    }
}
