using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyDocs.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class DocumentReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "document_id",
                table: "tasks",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "reminder_months",
                table: "documents",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reminder_note",
                table: "documents",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "reminder_on",
                table: "documents",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reminder_person_id",
                table: "documents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "reminder_start",
                table: "documents",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "reminders",
                table: "calendar_feeds",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_tasks_document_id",
                table: "tasks",
                column: "document_id");

            migrationBuilder.CreateIndex(
                name: "ix_documents_reminder_on",
                table: "documents",
                column: "reminder_on",
                filter: "reminder_on IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_documents_reminder_person_id",
                table: "documents",
                column: "reminder_person_id");

            migrationBuilder.AddForeignKey(
                name: "fk_documents_persons_reminder_person_id",
                table: "documents",
                column: "reminder_person_id",
                principalTable: "persons",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_tasks_documents_document_id",
                table: "tasks",
                column: "document_id",
                principalTable: "documents",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_documents_persons_reminder_person_id",
                table: "documents");

            migrationBuilder.DropForeignKey(
                name: "fk_tasks_documents_document_id",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_tasks_document_id",
                table: "tasks");

            migrationBuilder.DropIndex(
                name: "ix_documents_reminder_on",
                table: "documents");

            migrationBuilder.DropIndex(
                name: "ix_documents_reminder_person_id",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "document_id",
                table: "tasks");

            migrationBuilder.DropColumn(
                name: "reminder_months",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "reminder_note",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "reminder_on",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "reminder_person_id",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "reminder_start",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "reminders",
                table: "calendar_feeds");
        }
    }
}
