using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261210185952_AddDrillingDays : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WsBitRuns",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellEventDayId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                DrillBitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Hours = table.Column<decimal>(type: "decimal(4,1)", precision: 4, scale: 1, nullable: true),
                Feet = table.Column<decimal>(type: "decimal(7,1)", precision: 7, scale: 1, nullable: true),
                WeightOnBit = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: true),
                RotaryRpm = table.Column<int>(type: "int", nullable: true),
                MotorRpm = table.Column<int>(type: "int", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsBitRuns", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsDrillBits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Number = table.Column<int>(type: "int", nullable: false),
                Size = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: true),
                Make = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                Type = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                SerialNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                DepthIn = table.Column<decimal>(type: "decimal(7,1)", precision: 7, scale: 1, nullable: true),
                DepthOut = table.Column<decimal>(type: "decimal(7,1)", precision: 7, scale: 1, nullable: true),
                Comments = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsDrillBits", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsDrillingDays",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellEventDayId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time", nullable: false),
                Depth = table.Column<decimal>(type: "decimal(7,1)", precision: 7, scale: 1, nullable: true),
                TrueVerticalDepth = table.Column<decimal>(type: "decimal(7,1)", precision: 7, scale: 1, nullable: true),
                PresentOperations = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                MudType = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                MudWeight = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                Viscosity = table.Column<decimal>(type: "decimal(5,0)", precision: 5, scale: 0, nullable: true),
                PlasticViscosity = table.Column<decimal>(type: "decimal(5,0)", precision: 5, scale: 0, nullable: true),
                YieldPoint = table.Column<decimal>(type: "decimal(5,0)", precision: 5, scale: 0, nullable: true),
                WaterLoss = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: true),
                Chlorides = table.Column<decimal>(type: "decimal(7,0)", precision: 7, scale: 0, nullable: true),
                Solids = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: true),
                Comments = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsDrillingDays", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsDrillingTimeLines",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellEventDayId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EndMinutes = table.Column<int>(type: "int", nullable: false),
                DrillingOperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Description = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                Depth = table.Column<decimal>(type: "decimal(7,1)", precision: 7, scale: 1, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsDrillingTimeLines", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsDrillingTimeLines_WsDrillingOperations_DrillingOperationId",
                    column: x => x.DrillingOperationId,
                    principalTable: "WsDrillingOperations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsBitRuns_DrillBitId_WellEventDayId",
            table: "WsBitRuns",
            columns: new[] { "DrillBitId", "WellEventDayId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsBitRuns_WellEventId",
            table: "WsBitRuns",
            column: "WellEventId");

        migrationBuilder.CreateIndex(
            name: "IX_WsDrillBits_WellEventId_Number",
            table: "WsDrillBits",
            columns: new[] { "WellEventId", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsDrillingDays_WellEventDayId",
            table: "WsDrillingDays",
            column: "WellEventDayId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsDrillingDays_WellEventId",
            table: "WsDrillingDays",
            column: "WellEventId");

        migrationBuilder.CreateIndex(
            name: "IX_WsDrillingTimeLines_DrillingOperationId",
            table: "WsDrillingTimeLines",
            column: "DrillingOperationId");

        migrationBuilder.CreateIndex(
            name: "IX_WsDrillingTimeLines_WellEventDayId",
            table: "WsDrillingTimeLines",
            column: "WellEventDayId");

        migrationBuilder.CreateIndex(
            name: "IX_WsDrillingTimeLines_WellEventId",
            table: "WsDrillingTimeLines",
            column: "WellEventId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WsBitRuns");

        migrationBuilder.DropTable(
            name: "WsDrillBits");

        migrationBuilder.DropTable(
            name: "WsDrillingDays");

        migrationBuilder.DropTable(
            name: "WsDrillingTimeLines");
    }
}
