using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261211093506_AddPumpingUnits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WsPumpingUnits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompletionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SetOn = table.Column<DateOnly>(type: "date", nullable: false),
                TakenOff = table.Column<DateOnly>(type: "date", nullable: true),
                Maker = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                Type = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                Designation = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                PeakTorque = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                StructureRating = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                MaxStroke = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                StrokesText = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                StrokeInUse = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                GearRatio = table.Column<decimal>(type: "decimal(7,3)", precision: 7, scale: 3, nullable: true),
                Rotation = table.Column<int>(type: "int", nullable: true),
                Counterbalance = table.Column<int>(type: "int", nullable: true),
                SerialNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                GearboxSerial = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                YearBuilt = table.Column<int>(type: "int", nullable: true),
                LeadLeft_Main = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                LeadLeft_Auxiliary = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                LeadLeft_FromEnd = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                LeadRight_Main = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                LeadRight_Auxiliary = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                LeadRight_FromEnd = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                LagLeft_Main = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                LagLeft_Auxiliary = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                LagLeft_FromEnd = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                LagRight_Main = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                LagRight_Auxiliary = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                LagRight_FromEnd = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                MotorKind = table.Column<int>(type: "int", nullable: true),
                MotorMaker = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                Horsepower = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                MotorRpm = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                MotorFrame = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                MotorSerial = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                MotorSheave = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                UnitSheave = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                BeltCount = table.Column<int>(type: "int", nullable: true),
                BeltSize = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                Comments = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsPumpingUnits", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsPumpingUnits_WsCompletions_CompletionId",
                    column: x => x.CompletionId,
                    principalTable: "WsCompletions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsPumpingUnits_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsPumpingUnitInspections",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                UnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                InspectedBy = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                Company = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                StrokesPerMinute = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                StrokeLength = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                Running = table.Column<int>(type: "int", nullable: true),
                RunTimePercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                GradesText = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                GearOilNeedsChanging = table.Column<bool>(type: "bit", nullable: false),
                Comments = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsPumpingUnitInspections", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsPumpingUnitInspections_WsPumpingUnits_UnitId",
                    column: x => x.UnitId,
                    principalTable: "WsPumpingUnits",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsPumpingUnitInspections_TenantId_UnitId_Date",
            table: "WsPumpingUnitInspections",
            columns: new[] { "TenantId", "UnitId", "Date" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WsPumpingUnitInspections_UnitId",
            table: "WsPumpingUnitInspections",
            column: "UnitId");

        migrationBuilder.CreateIndex(
            name: "IX_WsPumpingUnitInspections_WellId",
            table: "WsPumpingUnitInspections",
            column: "WellId");

        migrationBuilder.CreateIndex(
            name: "IX_WsPumpingUnits_CompletionId",
            table: "WsPumpingUnits",
            column: "CompletionId");

        migrationBuilder.CreateIndex(
            name: "IX_WsPumpingUnits_TenantId_CompletionId_SetOn",
            table: "WsPumpingUnits",
            columns: new[] { "TenantId", "CompletionId", "SetOn" });

        migrationBuilder.CreateIndex(
            name: "IX_WsPumpingUnits_WellId",
            table: "WsPumpingUnits",
            column: "WellId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WsPumpingUnitInspections");

        migrationBuilder.DropTable(
            name: "WsPumpingUnits");
    }
}
