using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261210184452_AddDrillingJobs : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "ProposedDepth",
            table: "WsWellbores",
            type: "decimal(9,2)",
            precision: 9,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "SpudDate",
            table: "WsWellbores",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "TotalDepthDate",
            table: "WsWellbores",
            type: "date",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "WsDrillingJobs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellboreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Rig = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                Supervisor = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                ProposedDepth = table.Column<decimal>(type: "decimal(7,1)", precision: 7, scale: 1, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsDrillingJobs", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsDrillingJobs_WellboreId",
            table: "WsDrillingJobs",
            column: "WellboreId");

        migrationBuilder.CreateIndex(
            name: "IX_WsDrillingJobs_WellEventId",
            table: "WsDrillingJobs",
            column: "WellEventId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WsDrillingJobs");

        migrationBuilder.DropColumn(
            name: "ProposedDepth",
            table: "WsWellbores");

        migrationBuilder.DropColumn(
            name: "SpudDate",
            table: "WsWellbores");

        migrationBuilder.DropColumn(
            name: "TotalDepthDate",
            table: "WsWellbores");
    }
}
