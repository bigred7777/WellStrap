using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261208042316_AddWellDetail : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WsCementTopMethods",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                table.PrimaryKey("PK_WsCementTopMethods", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsComponentTypes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false),
                IsMainPipe = table.Column<bool>(type: "bit", nullable: false),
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
                table.PrimaryKey("PK_WsComponentTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsFluidLevels",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompletionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Depth = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false),
                IsStable = table.Column<bool>(type: "bit", nullable: false),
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
                table.PrimaryKey("PK_WsFluidLevels", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsFluidLevels_WsCompletions_CompletionId",
                    column: x => x.CompletionId,
                    principalTable: "WsCompletions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsFluidLevels_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsFormationTops",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellboreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FormationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Top = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                Bottom = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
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
                table.PrimaryKey("PK_WsFormationTops", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsFormationTops_WsListItems_FormationId",
                    column: x => x.FormationId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsFormationTops_WsWellbores_WellboreId",
                    column: x => x.WellboreId,
                    principalTable: "WsWellbores",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsFormationTops_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsHoleSections",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellboreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Top = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                Bottom = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                Diameter = table.Column<decimal>(type: "decimal(7,3)", precision: 7, scale: 3, nullable: false),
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
                table.PrimaryKey("PK_WsHoleSections", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsHoleSections_WsWellbores_WellboreId",
                    column: x => x.WellboreId,
                    principalTable: "WsWellbores",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsHoleSections_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsPerforations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellboreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompletionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Top = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                Bottom = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                OpenedDate = table.Column<DateOnly>(type: "date", nullable: true),
                ClosedDate = table.Column<DateOnly>(type: "date", nullable: true),
                IsOpenHole = table.Column<bool>(type: "bit", nullable: false),
                ShotsPerFoot = table.Column<int>(type: "int", nullable: true),
                TotalShots = table.Column<int>(type: "int", nullable: true),
                HoleDiameter = table.Column<decimal>(type: "decimal(7,3)", precision: 7, scale: 3, nullable: true),
                GunType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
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
                table.PrimaryKey("PK_WsPerforations", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsPerforations_WsCompletions_CompletionId",
                    column: x => x.CompletionId,
                    principalTable: "WsCompletions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsPerforations_WsWellbores_WellboreId",
                    column: x => x.WellboreId,
                    principalTable: "WsWellbores",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsPerforations_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsPlugTypes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                table.PrimaryKey("PK_WsPlugTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsStringTypes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Code = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false),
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
                table.PrimaryKey("PK_WsStringTypes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "WsPlugs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellboreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PlugTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Top = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                Bottom = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                Diameter = table.Column<decimal>(type: "decimal(7,3)", precision: 7, scale: 3, nullable: true),
                BlocksWellbore = table.Column<bool>(type: "bit", nullable: false),
                SetDate = table.Column<DateOnly>(type: "date", nullable: true),
                RemovedDate = table.Column<DateOnly>(type: "date", nullable: true),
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
                table.PrimaryKey("PK_WsPlugs", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsPlugs_WsPlugTypes_PlugTypeId",
                    column: x => x.PlugTypeId,
                    principalTable: "WsPlugTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsPlugs_WsWellbores_WellboreId",
                    column: x => x.WellboreId,
                    principalTable: "WsWellbores",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsPlugs_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsStrings",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellboreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompletionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                StringTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false),
                RunDate = table.Column<DateOnly>(type: "date", nullable: false),
                PulledDate = table.Column<DateOnly>(type: "date", nullable: true),
                TopDepth = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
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
                table.PrimaryKey("PK_WsStrings", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsStrings_WsCompletions_CompletionId",
                    column: x => x.CompletionId,
                    principalTable: "WsCompletions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsStrings_WsStringTypes_StringTypeId",
                    column: x => x.StringTypeId,
                    principalTable: "WsStringTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsStrings_WsWellbores_WellboreId",
                    column: x => x.WellboreId,
                    principalTable: "WsWellbores",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsStrings_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsCementJobs",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellboreId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StringId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Top = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                Bottom = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                TopMethodId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                JobDate = table.Column<DateOnly>(type: "date", nullable: true),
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
                table.PrimaryKey("PK_WsCementJobs", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsCementJobs_WsCementTopMethods_TopMethodId",
                    column: x => x.TopMethodId,
                    principalTable: "WsCementTopMethods",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCementJobs_WsStrings_StringId",
                    column: x => x.StringId,
                    principalTable: "WsStrings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCementJobs_WsWellbores_WellboreId",
                    column: x => x.WellboreId,
                    principalTable: "WsWellbores",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsCementJobs_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsStringComponents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                StringId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Sequence = table.Column<int>(type: "int", nullable: false),
                ComponentTypeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Quantity = table.Column<int>(type: "int", nullable: false),
                Length = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                OutsideDiameter = table.Column<decimal>(type: "decimal(7,3)", precision: 7, scale: 3, nullable: true),
                InsideDiameter = table.Column<decimal>(type: "decimal(7,3)", precision: 7, scale: 3, nullable: true),
                Weight = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: true),
                Grade = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                Connection = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                Coating = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                Manufacturer = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Model = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                SerialNumber = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                Comments = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsStringComponents", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsStringComponents_WsComponentTypes_ComponentTypeId",
                    column: x => x.ComponentTypeId,
                    principalTable: "WsComponentTypes",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsStringComponents_WsStrings_StringId",
                    column: x => x.StringId,
                    principalTable: "WsStrings",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WsCementStages",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CementJobId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Sequence = table.Column<int>(type: "int", nullable: false),
                Kind = table.Column<int>(type: "int", nullable: false),
                Sacks = table.Column<int>(type: "int", nullable: true),
                CementClass = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                SlurryWeight = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                Yield = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                Comments = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsCementStages", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsCementStages_WsCementJobs_CementJobId",
                    column: x => x.CementJobId,
                    principalTable: "WsCementJobs",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsCementJobs_StringId",
            table: "WsCementJobs",
            column: "StringId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCementJobs_TopMethodId",
            table: "WsCementJobs",
            column: "TopMethodId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCementJobs_WellboreId",
            table: "WsCementJobs",
            column: "WellboreId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCementJobs_WellId",
            table: "WsCementJobs",
            column: "WellId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCementStages_CementJobId",
            table: "WsCementStages",
            column: "CementJobId");

        migrationBuilder.CreateIndex(
            name: "IX_WsCementTopMethods_TenantId_Name",
            table: "WsCementTopMethods",
            columns: new[] { "TenantId", "Name" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WsComponentTypes_TenantId_Kind_Name",
            table: "WsComponentTypes",
            columns: new[] { "TenantId", "Kind", "Name" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WsFluidLevels_CompletionId_Date_Kind",
            table: "WsFluidLevels",
            columns: new[] { "CompletionId", "Date", "Kind" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsFluidLevels_WellId",
            table: "WsFluidLevels",
            column: "WellId");

        migrationBuilder.CreateIndex(
            name: "IX_WsFormationTops_FormationId",
            table: "WsFormationTops",
            column: "FormationId");

        migrationBuilder.CreateIndex(
            name: "IX_WsFormationTops_WellboreId_FormationId",
            table: "WsFormationTops",
            columns: new[] { "WellboreId", "FormationId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsFormationTops_WellId",
            table: "WsFormationTops",
            column: "WellId");

        migrationBuilder.CreateIndex(
            name: "IX_WsHoleSections_WellboreId",
            table: "WsHoleSections",
            column: "WellboreId");

        migrationBuilder.CreateIndex(
            name: "IX_WsHoleSections_WellId",
            table: "WsHoleSections",
            column: "WellId");

        migrationBuilder.CreateIndex(
            name: "IX_WsPerforations_CompletionId",
            table: "WsPerforations",
            column: "CompletionId");

        migrationBuilder.CreateIndex(
            name: "IX_WsPerforations_WellboreId",
            table: "WsPerforations",
            column: "WellboreId");

        migrationBuilder.CreateIndex(
            name: "IX_WsPerforations_WellId",
            table: "WsPerforations",
            column: "WellId");

        migrationBuilder.CreateIndex(
            name: "IX_WsPlugs_PlugTypeId",
            table: "WsPlugs",
            column: "PlugTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_WsPlugs_WellboreId",
            table: "WsPlugs",
            column: "WellboreId");

        migrationBuilder.CreateIndex(
            name: "IX_WsPlugs_WellId",
            table: "WsPlugs",
            column: "WellId");

        migrationBuilder.CreateIndex(
            name: "IX_WsPlugTypes_TenantId_Name",
            table: "WsPlugTypes",
            columns: new[] { "TenantId", "Name" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_WsStringComponents_ComponentTypeId",
            table: "WsStringComponents",
            column: "ComponentTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_WsStringComponents_StringId_Sequence",
            table: "WsStringComponents",
            columns: new[] { "StringId", "Sequence" });

        migrationBuilder.CreateIndex(
            name: "IX_WsStrings_CompletionId",
            table: "WsStrings",
            column: "CompletionId");

        migrationBuilder.CreateIndex(
            name: "IX_WsStrings_StringTypeId",
            table: "WsStrings",
            column: "StringTypeId");

        migrationBuilder.CreateIndex(
            name: "IX_WsStrings_WellboreId_CompletionId_StringTypeId_RunDate",
            table: "WsStrings",
            columns: new[] { "WellboreId", "CompletionId", "StringTypeId", "RunDate" });

        migrationBuilder.CreateIndex(
            name: "IX_WsStrings_WellId",
            table: "WsStrings",
            column: "WellId");

        migrationBuilder.CreateIndex(
            name: "IX_WsStringTypes_TenantId_Code",
            table: "WsStringTypes",
            columns: new[] { "TenantId", "Code" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WsCementStages");

        migrationBuilder.DropTable(
            name: "WsFluidLevels");

        migrationBuilder.DropTable(
            name: "WsFormationTops");

        migrationBuilder.DropTable(
            name: "WsHoleSections");

        migrationBuilder.DropTable(
            name: "WsPerforations");

        migrationBuilder.DropTable(
            name: "WsPlugs");

        migrationBuilder.DropTable(
            name: "WsStringComponents");

        migrationBuilder.DropTable(
            name: "WsCementJobs");

        migrationBuilder.DropTable(
            name: "WsPlugTypes");

        migrationBuilder.DropTable(
            name: "WsComponentTypes");

        migrationBuilder.DropTable(
            name: "WsCementTopMethods");

        migrationBuilder.DropTable(
            name: "WsStrings");

        migrationBuilder.DropTable(
            name: "WsStringTypes");
    }
}
