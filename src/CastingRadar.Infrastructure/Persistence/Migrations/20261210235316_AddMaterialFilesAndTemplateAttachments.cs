using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastingRadar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMaterialFilesAndTemplateAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ContentType",
                table: "MaterialVersions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FileName",
                table: "MaterialVersions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "SizeBytes",
                table: "MaterialVersions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StorageKey",
                table: "MaterialVersions",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttachmentKinds",
                table: "EmailTemplates",
                type: "text",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ContentType",
                table: "MaterialVersions");

            migrationBuilder.DropColumn(
                name: "FileName",
                table: "MaterialVersions");

            migrationBuilder.DropColumn(
                name: "SizeBytes",
                table: "MaterialVersions");

            migrationBuilder.DropColumn(
                name: "StorageKey",
                table: "MaterialVersions");

            migrationBuilder.DropColumn(
                name: "AttachmentKinds",
                table: "EmailTemplates");
        }
    }
}
