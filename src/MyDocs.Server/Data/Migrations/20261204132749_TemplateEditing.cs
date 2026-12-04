using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyDocs.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class TemplateEditing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "document_id",
                table: "webdav_sessions",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "template_id",
                table: "webdav_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "customized",
                table: "templates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "renamed",
                table: "templates",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_webdav_sessions_template_id",
                table: "webdav_sessions",
                column: "template_id");

            migrationBuilder.AddForeignKey(
                name: "fk_webdav_sessions_templates_template_id",
                table: "webdav_sessions",
                column: "template_id",
                principalTable: "templates",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_webdav_sessions_templates_template_id",
                table: "webdav_sessions");

            migrationBuilder.DropIndex(
                name: "ix_webdav_sessions_template_id",
                table: "webdav_sessions");

            migrationBuilder.DropColumn(
                name: "template_id",
                table: "webdav_sessions");

            migrationBuilder.DropColumn(
                name: "customized",
                table: "templates");

            migrationBuilder.DropColumn(
                name: "renamed",
                table: "templates");

            migrationBuilder.AlterColumn<Guid>(
                name: "document_id",
                table: "webdav_sessions",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
