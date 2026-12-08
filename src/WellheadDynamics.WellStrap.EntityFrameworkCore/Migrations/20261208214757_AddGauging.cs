using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261208214757_AddGauging : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "ClosedThrough",
            table: "WsBatteries",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Comments",
            table: "WsBatteries",
            type: "nvarchar(2000)",
            maxLength: 2000,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "Latitude",
            table: "WsBatteries",
            type: "decimal(9,6)",
            precision: 9,
            scale: 6,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "Longitude",
            table: "WsBatteries",
            type: "decimal(9,6)",
            precision: 9,
            scale: 6,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "RouteId",
            table: "WsBatteries",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "WsBatteryDailyProduction",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Oil = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Water = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Gas = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                OilStock = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                OilPreviousStock = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                OilMeters = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                OilTickets = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                OilDirect = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                WaterStock = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                WaterPreviousStock = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                WaterMeters = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                WaterTickets = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                WaterDirect = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                GasMeters = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                GasDirect = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                IsOilEstimated = table.Column<bool>(type: "bit", nullable: false),
                IsWaterEstimated = table.Column<bool>(type: "bit", nullable: false),
                IsGasEstimated = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsBatteryDailyProduction", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsBatteryDailyProduction_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsDirectEntries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Oil = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Water = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                Gas = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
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
                table.PrimaryKey("PK_WsDirectEntries", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsDirectEntries_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsMeters",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Product = table.Column<int>(type: "int", nullable: false),
                Counts = table.Column<int>(type: "int", nullable: false),
                MeterTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                Comments = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsMeters", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsMeters_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsMeters_WsListItems_MeterTypeId",
                    column: x => x.MeterTypeId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsTanks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Product = table.Column<int>(type: "int", nullable: false),
                NominalCapacity = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                BarrelsPerInch = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                UsesStrapTable = table.Column<bool>(type: "bit", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                Comments = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsTanks", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsTanks_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsMeterDailyVolumes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                MeterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Volume = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                IsEstimated = table.Column<bool>(type: "bit", nullable: false),
                DaysCovered = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsMeterDailyVolumes", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsMeterDailyVolumes_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsMeterDailyVolumes_WsMeters_MeterId",
                    column: x => x.MeterId,
                    principalTable: "WsMeters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsMeterReadings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                MeterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Reading = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                Adjustment = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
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
                table.PrimaryKey("PK_WsMeterReadings", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsMeterReadings_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsMeterReadings_WsMeters_MeterId",
                    column: x => x.MeterId,
                    principalTable: "WsMeters",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsRunTickets",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                TicketNumber = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                OpeningHeight = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: true),
                ClosingHeight = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: true),
                Barrels = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                DispositionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                PurchaserTransporterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                BsAndW = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                Gravity = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                Temperature = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: true),
                SealOff = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                SealOn = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                Time = table.Column<TimeOnly>(type: "time", nullable: true),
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
                table.PrimaryKey("PK_WsRunTickets", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsRunTickets_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsRunTickets_WsListItems_DispositionId",
                    column: x => x.DispositionId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsRunTickets_WsListItems_PurchaserTransporterId",
                    column: x => x.PurchaserTransporterId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsRunTickets_WsTanks_TankId",
                    column: x => x.TankId,
                    principalTable: "WsTanks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsStrapTables",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsStrapTables", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsStrapTables_WsTanks_TankId",
                    column: x => x.TankId,
                    principalTable: "WsTanks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsTankDailyVolumes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Volume = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                WaterInOil = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                IsEstimated = table.Column<bool>(type: "bit", nullable: false),
                DaysCovered = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsTankDailyVolumes", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsTankDailyVolumes_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsTankDailyVolumes_WsTanks_TankId",
                    column: x => x.TankId,
                    principalTable: "WsTanks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsTankGauges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                TankId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Height = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                WaterInOil = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                SealOff = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                SealOn = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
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
                table.PrimaryKey("PK_WsTankGauges", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsTankGauges_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsTankGauges_WsTanks_TankId",
                    column: x => x.TankId,
                    principalTable: "WsTanks",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsStrapTableRows",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                StrapTableId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Height = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false),
                Barrels = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                BarrelsPerInch = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsStrapTableRows", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsStrapTableRows_WsStrapTables_StrapTableId",
                    column: x => x.StrapTableId,
                    principalTable: "WsStrapTables",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsBatteries_RouteId",
            table: "WsBatteries",
            column: "RouteId");

        migrationBuilder.CreateIndex(
            name: "IX_WsBatteryDailyProduction_BatteryId_Date",
            table: "WsBatteryDailyProduction",
            columns: new[] { "BatteryId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsDirectEntries_BatteryId_Date",
            table: "WsDirectEntries",
            columns: new[] { "BatteryId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsMeterDailyVolumes_BatteryId_Date",
            table: "WsMeterDailyVolumes",
            columns: new[] { "BatteryId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_WsMeterDailyVolumes_MeterId_Date",
            table: "WsMeterDailyVolumes",
            columns: new[] { "MeterId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsMeterReadings_BatteryId_Date",
            table: "WsMeterReadings",
            columns: new[] { "BatteryId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_WsMeterReadings_MeterId_Date",
            table: "WsMeterReadings",
            columns: new[] { "MeterId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsMeters_BatteryId_Name",
            table: "WsMeters",
            columns: new[] { "BatteryId", "Name" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_WsMeters_MeterTypeId",
            table: "WsMeters",
            column: "MeterTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_WsRunTickets_BatteryId_Date",
            table: "WsRunTickets",
            columns: new[] { "BatteryId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_WsRunTickets_DispositionId",
            table: "WsRunTickets",
            column: "DispositionId");

        migrationBuilder.CreateIndex(
            name: "IX_WsRunTickets_PurchaserTransporterId",
            table: "WsRunTickets",
            column: "PurchaserTransporterId");

        migrationBuilder.CreateIndex(
            name: "IX_WsRunTickets_TankId_Date_TicketNumber",
            table: "WsRunTickets",
            columns: new[] { "TankId", "Date", "TicketNumber" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsStrapTableRows_StrapTableId",
            table: "WsStrapTableRows",
            column: "StrapTableId");

        migrationBuilder.CreateIndex(
            name: "IX_WsStrapTables_TankId_EffectiveDate",
            table: "WsStrapTables",
            columns: new[] { "TankId", "EffectiveDate" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsTankDailyVolumes_BatteryId_Date",
            table: "WsTankDailyVolumes",
            columns: new[] { "BatteryId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_WsTankDailyVolumes_TankId_Date",
            table: "WsTankDailyVolumes",
            columns: new[] { "TankId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsTankGauges_BatteryId_Date",
            table: "WsTankGauges",
            columns: new[] { "BatteryId", "Date" });

        migrationBuilder.CreateIndex(
            name: "IX_WsTankGauges_TankId_Date",
            table: "WsTankGauges",
            columns: new[] { "TankId", "Date" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsTanks_BatteryId_Name",
            table: "WsTanks",
            columns: new[] { "BatteryId", "Name" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.AddForeignKey(
            name: "FK_WsBatteries_WsListItems_RouteId",
            table: "WsBatteries",
            column: "RouteId",
            principalTable: "WsListItems",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_WsBatteries_WsListItems_RouteId",
            table: "WsBatteries");

        migrationBuilder.DropTable(
            name: "WsBatteryDailyProduction");

        migrationBuilder.DropTable(
            name: "WsDirectEntries");

        migrationBuilder.DropTable(
            name: "WsMeterDailyVolumes");

        migrationBuilder.DropTable(
            name: "WsMeterReadings");

        migrationBuilder.DropTable(
            name: "WsRunTickets");

        migrationBuilder.DropTable(
            name: "WsStrapTableRows");

        migrationBuilder.DropTable(
            name: "WsTankDailyVolumes");

        migrationBuilder.DropTable(
            name: "WsTankGauges");

        migrationBuilder.DropTable(
            name: "WsMeters");

        migrationBuilder.DropTable(
            name: "WsStrapTables");

        migrationBuilder.DropTable(
            name: "WsTanks");

        migrationBuilder.DropIndex(
            name: "IX_WsBatteries_RouteId",
            table: "WsBatteries");

        migrationBuilder.DropColumn(
            name: "ClosedThrough",
            table: "WsBatteries");

        migrationBuilder.DropColumn(
            name: "Comments",
            table: "WsBatteries");

        migrationBuilder.DropColumn(
            name: "Latitude",
            table: "WsBatteries");

        migrationBuilder.DropColumn(
            name: "Longitude",
            table: "WsBatteries");

        migrationBuilder.DropColumn(
            name: "RouteId",
            table: "WsBatteries");
    }
}
