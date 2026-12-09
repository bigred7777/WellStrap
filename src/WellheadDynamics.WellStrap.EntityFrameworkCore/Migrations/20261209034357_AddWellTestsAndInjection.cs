using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261209034357_AddWellTestsAndInjection : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WsInjectionDailyVolumes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CompletionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Product = table.Column<int>(type: "int", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Volume = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                IsEstimated = table.Column<bool>(type: "bit", nullable: false),
                DaysCovered = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsInjectionDailyVolumes", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsInjectionDailyVolumes_WsCompletions_CompletionId",
                    column: x => x.CompletionId,
                    principalTable: "WsCompletions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsInjectionReadings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CompletionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Product = table.Column<int>(type: "int", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Reading = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                Adjustment = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                TubingPressure = table.Column<int>(type: "int", nullable: true),
                CasingPressure = table.Column<int>(type: "int", nullable: true),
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
                table.PrimaryKey("PK_WsInjectionReadings", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsInjectionReadings_WsCompletions_CompletionId",
                    column: x => x.CompletionId,
                    principalTable: "WsCompletions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsWellTests",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CompletionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                TestHours = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
                OilVolume = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                WaterVolume = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                GasVolume = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                GasInjected = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                OilRate = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                WaterRate = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                GasRate = table.Column<decimal>(type: "decimal(14,2)", precision: 14, scale: 2, nullable: false),
                UseForAllocation = table.Column<bool>(type: "bit", nullable: false),
                TubingPressure = table.Column<int>(type: "int", nullable: true),
                CasingPressure = table.Column<int>(type: "int", nullable: true),
                LinePressure = table.Column<int>(type: "int", nullable: true),
                Choke = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                StrokesPerMinute = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                StrokeLength = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: true),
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
                table.PrimaryKey("PK_WsWellTests", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsWellTests_WsCompletions_CompletionId",
                    column: x => x.CompletionId,
                    principalTable: "WsCompletions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsInjectionDailyVolumes_CompletionId_Product_Date",
            table: "WsInjectionDailyVolumes",
            columns: new[] { "CompletionId", "Product", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsInjectionDailyVolumes_Date",
            table: "WsInjectionDailyVolumes",
            column: "Date");

        migrationBuilder.CreateIndex(
            name: "IX_WsInjectionReadings_CompletionId_Product_Date",
            table: "WsInjectionReadings",
            columns: new[] { "CompletionId", "Product", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsInjectionReadings_Date",
            table: "WsInjectionReadings",
            column: "Date");

        migrationBuilder.CreateIndex(
            name: "IX_WsWellTests_CompletionId_Date",
            table: "WsWellTests",
            columns: new[] { "CompletionId", "Date" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WsInjectionDailyVolumes");

        migrationBuilder.DropTable(
            name: "WsInjectionReadings");

        migrationBuilder.DropTable(
            name: "WsWellTests");
    }
}
