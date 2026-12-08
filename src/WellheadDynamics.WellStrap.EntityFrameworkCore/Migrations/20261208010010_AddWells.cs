using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261208010010_AddWells : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WsCompletionClasses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Code = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                IsProducing = table.Column<bool>(type: "bit", nullable: false),
                IsInjection = table.Column<bool>(type: "bit", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsCompletionClasses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsCompletionStatuses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Code = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                IsProducing = table.Column<bool>(type: "bit", nullable: false),
                IncludeInAllocation = table.Column<bool>(type: "bit", nullable: false),
                InjectionReportingRequired = table.Column<bool>(type: "bit", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsCompletionStatuses", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsLiftTypes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Code = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsLiftTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsListItems",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Kind = table.Column<int>(type: "int", nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsListItems", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsOperators",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                LeaseIdLabel = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                WellIdLabel = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                AuxId1Label = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                AuxId2Label = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                table.PrimaryKey("PK_WsOperators", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsBatteries",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                OperatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                table.PrimaryKey("PK_WsBatteries", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsBatteries_WsOperators_OperatorId",
                    column: x => x.OperatorId,
                    principalTable: "WsOperators",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsLeases",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                OperatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                OfficialName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                RegulatoryId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                CompanyLeaseId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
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
                table.PrimaryKey("PK_WsLeases", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsLeases_WsOperators_OperatorId",
                    column: x => x.OperatorId,
                    principalTable: "WsOperators",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsWells",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LeaseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellNumber = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                OfficialWellNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                ApiNumber = table.Column<string>(type: "nvarchar(14)", maxLength: 14, nullable: true),
                ApiWellPart = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                State = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: true),
                County = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                CompanyWellId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                RegulatoryId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                AuxId1 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                AuxId2 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                WellGroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                table.PrimaryKey("PK_WsWells", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsWells_WsLeases_LeaseId",
                    column: x => x.LeaseId,
                    principalTable: "WsLeases",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsWells_WsListItems_WellGroupId",
                    column: x => x.WellGroupId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsWellbores",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Number = table.Column<int>(type: "int", nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                Section = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Block = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Survey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                FootageCalls = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                GeneralLocation = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                DrivingDirections = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                GroundElevation = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                KellyBushingHeight = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                DepthReference = table.Column<int>(type: "int", nullable: true),
                TotalDepth = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                PlugBackDepth = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                KickOffPoint = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                EndOfCurve = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                IsHorizontal = table.Column<bool>(type: "bit", nullable: false),
                Comments = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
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
                table.PrimaryKey("PK_WsWellbores", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsWellbores_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WsCompletions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellboreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Number = table.Column<int>(type: "int", nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                FieldId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RegulatoryId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                RegulatoryLeaseName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                RegulatoryWellNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                WorkingInterest = table.Column<decimal>(type: "decimal(9,8)", precision: 9, scale: 8, nullable: true),
                NetOilInterest = table.Column<decimal>(type: "decimal(9,8)", precision: 9, scale: 8, nullable: true),
                NetGasInterest = table.Column<decimal>(type: "decimal(9,8)", precision: 9, scale: 8, nullable: true),
                OilGravity = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                WaterSpecificGravity = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: true),
                GasSpecificGravity = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: true),
                AuxId1 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                AuxId2 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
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
                table.PrimaryKey("PK_WsCompletions", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsCompletions_WsListItems_FieldId",
                    column: x => x.FieldId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCompletions_WsWellbores_WellboreId",
                    column: x => x.WellboreId,
                    principalTable: "WsWellbores",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCompletions_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsCompletionAssignments",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CompletionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                StatusId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClassId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LiftTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                BatteryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                AreaOfficeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                SuperintendentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ForemanId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                EngineerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                RouteId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Comments = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsCompletionAssignments", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsCompletionAssignments_WsBatteries_BatteryId",
                    column: x => x.BatteryId,
                    principalTable: "WsBatteries",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCompletionAssignments_WsCompletionClasses_ClassId",
                    column: x => x.ClassId,
                    principalTable: "WsCompletionClasses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCompletionAssignments_WsCompletionStatuses_StatusId",
                    column: x => x.StatusId,
                    principalTable: "WsCompletionStatuses",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCompletionAssignments_WsCompletions_CompletionId",
                    column: x => x.CompletionId,
                    principalTable: "WsCompletions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_WsCompletionAssignments_WsLiftTypes_LiftTypeId",
                    column: x => x.LiftTypeId,
                    principalTable: "WsLiftTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCompletionAssignments_WsListItems_AreaOfficeId",
                    column: x => x.AreaOfficeId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCompletionAssignments_WsListItems_EngineerId",
                    column: x => x.EngineerId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCompletionAssignments_WsListItems_ForemanId",
                    column: x => x.ForemanId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCompletionAssignments_WsListItems_RouteId",
                    column: x => x.RouteId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCompletionAssignments_WsListItems_SuperintendentId",
                    column: x => x.SuperintendentId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsBatteries_OperatorId",
            table: "WsBatteries",
            column: "OperatorId");

        migrationBuilder.CreateIndex(
            name: "IX_WsBatteries_TenantId_Name",
            table: "WsBatteries",
            columns: new[] { "TenantId", "Name" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionAssignments_AreaOfficeId",
            table: "WsCompletionAssignments",
            column: "AreaOfficeId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionAssignments_BatteryId",
            table: "WsCompletionAssignments",
            column: "BatteryId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionAssignments_ClassId",
            table: "WsCompletionAssignments",
            column: "ClassId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionAssignments_CompletionId_EffectiveDate",
            table: "WsCompletionAssignments",
            columns: new[] { "CompletionId", "EffectiveDate" },
            unique: true,
            descending: new[] { false, true });

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionAssignments_EngineerId",
            table: "WsCompletionAssignments",
            column: "EngineerId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionAssignments_ForemanId",
            table: "WsCompletionAssignments",
            column: "ForemanId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionAssignments_LiftTypeId",
            table: "WsCompletionAssignments",
            column: "LiftTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionAssignments_RouteId",
            table: "WsCompletionAssignments",
            column: "RouteId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionAssignments_StatusId",
            table: "WsCompletionAssignments",
            column: "StatusId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionAssignments_SuperintendentId",
            table: "WsCompletionAssignments",
            column: "SuperintendentId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionClasses_TenantId_Code",
            table: "WsCompletionClasses",
            columns: new[] { "TenantId", "Code" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletions_FieldId",
            table: "WsCompletions",
            column: "FieldId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletions_WellboreId_Number",
            table: "WsCompletions",
            columns: new[] { "WellboreId", "Number" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletions_WellId",
            table: "WsCompletions",
            column: "WellId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCompletionStatuses_TenantId_Code",
            table: "WsCompletionStatuses",
            columns: new[] { "TenantId", "Code" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WsLeases_OperatorId_Name",
            table: "WsLeases",
            columns: new[] { "OperatorId", "Name" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_WsLiftTypes_TenantId_Code",
            table: "WsLiftTypes",
            columns: new[] { "TenantId", "Code" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WsListItems_TenantId_Kind_Name",
            table: "WsListItems",
            columns: new[] { "TenantId", "Kind", "Name" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WsOperators_TenantId_Name",
            table: "WsOperators",
            columns: new[] { "TenantId", "Name" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_WsWellbores_WellId_Number",
            table: "WsWellbores",
            columns: new[] { "WellId", "Number" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_WsWells_LeaseId_WellNumber",
            table: "WsWells",
            columns: new[] { "LeaseId", "WellNumber" },
            unique: true,
            filter: "[IsDeleted] = 0");

        migrationBuilder.CreateIndex(
            name: "IX_WsWells_TenantId_ApiWellPart",
            table: "WsWells",
            columns: new[] { "TenantId", "ApiWellPart" },
            unique: true,
            filter: "[IsDeleted] = 0 AND [ApiWellPart] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WsWells_WellGroupId",
            table: "WsWells",
            column: "WellGroupId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WsCompletionAssignments");

        migrationBuilder.DropTable(
            name: "WsBatteries");

        migrationBuilder.DropTable(
            name: "WsCompletionClasses");

        migrationBuilder.DropTable(
            name: "WsCompletionStatuses");

        migrationBuilder.DropTable(
            name: "WsCompletions");

        migrationBuilder.DropTable(
            name: "WsLiftTypes");

        migrationBuilder.DropTable(
            name: "WsWellbores");

        migrationBuilder.DropTable(
            name: "WsWells");

        migrationBuilder.DropTable(
            name: "WsLeases");

        migrationBuilder.DropTable(
            name: "WsListItems");

        migrationBuilder.DropTable(
            name: "WsOperators");
    }
}
