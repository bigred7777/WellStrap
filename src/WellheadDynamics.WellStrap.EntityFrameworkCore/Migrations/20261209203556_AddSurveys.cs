using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261209203556_AddSurveys : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WsSurveys",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellboreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SurveyDate = table.Column<DateOnly>(type: "date", nullable: false),
                Type = table.Column<int>(type: "int", nullable: false),
                Company = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                AzimuthReference = table.Column<int>(type: "int", nullable: false),
                VerticalSectionAzimuth = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                IsDefinitive = table.Column<bool>(type: "bit", nullable: false),
                Comments = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsSurveys", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsSurveys_WsWellbores_WellboreId",
                    column: x => x.WellboreId,
                    principalTable: "WsWellbores",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsSurveys_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsSurveyStations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                SurveyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                MeasuredDepth = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                Inclination = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                Azimuth = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsSurveyStations", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsSurveyStations_WsSurveys_SurveyId",
                    column: x => x.SurveyId,
                    principalTable: "WsSurveys",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsSurveys_WellboreId",
            table: "WsSurveys",
            column: "WellboreId");

        migrationBuilder.CreateIndex(
            name: "IX_WsSurveys_WellId",
            table: "WsSurveys",
            column: "WellId");

        migrationBuilder.CreateIndex(
            name: "IX_WsSurveyStations_SurveyId_MeasuredDepth",
            table: "WsSurveyStations",
            columns: new[] { "SurveyId", "MeasuredDepth" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WsSurveyStations");

        migrationBuilder.DropTable(
            name: "WsSurveys");
    }
}
