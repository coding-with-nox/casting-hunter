using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastingRadar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCrmFase3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ActualsNotes",
                table: "Replicas",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ActualsRecordedAt",
                table: "Replicas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Attendance",
                table: "Replicas",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Revenue",
                table: "Replicas",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ApprovedAt",
                table: "Materials",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedVersionId",
                table: "Materials",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Visibility",
                table: "Materials",
                type: "text",
                nullable: false,
                defaultValue: "Interno");

            migrationBuilder.CreateTable(
                name: "DistributionSettings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FollowUpEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    Cron = table.Column<string>(type: "text", nullable: false),
                    TimeZone = table.Column<string>(type: "text", nullable: false),
                    FirstReminderDays = table.Column<int>(type: "integer", nullable: false),
                    SecondReminderDays = table.Column<int>(type: "integer", nullable: false),
                    LossReasons = table.Column<string>(type: "text", nullable: false),
                    OwnerId = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistributionSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MaterialVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MaterialId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Url = table.Column<string>(type: "text", nullable: false),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    OwnerId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaterialVersions_Materials_MaterialId",
                        column: x => x.MaterialId,
                        principalTable: "Materials",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DistributionSettings_OwnerId",
                table: "DistributionSettings",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_MaterialVersions_MaterialId_Number",
                table: "MaterialVersions",
                columns: new[] { "MaterialId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MaterialVersions_OwnerId",
                table: "MaterialVersions",
                column: "OwnerId");

            // Ogni materiale esistente diventa la sua versione 1 (stesso link, nessuna approvata, visibilita' Interno).
            migrationBuilder.Sql(
                "INSERT INTO \"MaterialVersions\" (\"Id\", \"MaterialId\", \"Number\", \"Url\", \"Notes\", \"OwnerId\", \"CreatedAt\") " +
                "SELECT \"Id\", \"Id\", 1, \"Url\", NULL, \"OwnerId\", \"CreatedAt\" FROM \"Materials\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DistributionSettings");

            migrationBuilder.DropTable(
                name: "MaterialVersions");

            migrationBuilder.DropColumn(
                name: "ActualsNotes",
                table: "Replicas");

            migrationBuilder.DropColumn(
                name: "ActualsRecordedAt",
                table: "Replicas");

            migrationBuilder.DropColumn(
                name: "Attendance",
                table: "Replicas");

            migrationBuilder.DropColumn(
                name: "Revenue",
                table: "Replicas");

            migrationBuilder.DropColumn(
                name: "ApprovedAt",
                table: "Materials");

            migrationBuilder.DropColumn(
                name: "ApprovedVersionId",
                table: "Materials");

            migrationBuilder.DropColumn(
                name: "Visibility",
                table: "Materials");
        }
    }
}
