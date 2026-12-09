using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261209091535_AddAllocations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WsBatteryAllocationDays",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Oil = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                Water = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                Gas = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                OilStatus = table.Column<int>(type: "int", nullable: false),
                WaterStatus = table.Column<int>(type: "int", nullable: false),
                GasStatus = table.Column<int>(type: "int", nullable: false),
                Participants = table.Column<int>(type: "int", nullable: false),
                Producing = table.Column<int>(type: "int", nullable: false),
                LackingTest = table.Column<int>(type: "int", nullable: false),
                OilTestTotal = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                WaterTestTotal = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                GasTestTotal = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsBatteryAllocationDays", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsBatteryAllocationDays_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsWellDailyAllocations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CompletionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Oil = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: true),
                Water = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: true),
                Gas = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: true),
                OilShare = table.Column<decimal>(type: "decimal(12,10)", precision: 12, scale: 10, nullable: true),
                WaterShare = table.Column<decimal>(type: "decimal(12,10)", precision: 12, scale: 10, nullable: true),
                GasShare = table.Column<decimal>(type: "decimal(12,10)", precision: 12, scale: 10, nullable: true),
                TestDate = table.Column<DateOnly>(type: "date", nullable: true),
                TestOilRate = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: true),
                TestWaterRate = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: true),
                TestGasRate = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: true),
                IsProducing = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsWellDailyAllocations", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsWellDailyAllocations_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsWellDailyAllocations_WsCompletions_CompletionId",
                    column: x => x.CompletionId,
                    principalTable: "WsCompletions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsBatteryAllocationDays_BatteryId_Date",
            table: "WsBatteryAllocationDays",
            columns: new[] { "BatteryId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsWellDailyAllocations_BatteryId_Date",
            table: "WsWellDailyAllocations",
            columns: new[] { "BatteryId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_WsWellDailyAllocations_CompletionId_Date",
            table: "WsWellDailyAllocations",
            columns: new[] { "CompletionId", "Date" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WsBatteryAllocationDays");

        migrationBuilder.DropTable(
            name: "WsWellDailyAllocations");
    }
}
