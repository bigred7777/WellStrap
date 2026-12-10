using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261210045945_AddWellEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "WsWellEvents",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Category = table.Column<int>(type: "int", nullable: false),
                ReasonId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                StatusId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Summary = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                DownFrom = table.Column<DateTime>(type: "datetime2", nullable: true),
                BackOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                WorkStarted = table.Column<DateOnly>(type: "date", nullable: true),
                WorkEnded = table.Column<DateOnly>(type: "date", nullable: true),
                Contractor = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                WhatFailed = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                FailureCause = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                FailureDepth = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                Comments = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                Recorded = table.Column<DateOnly>(type: "date", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsWellEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsWellEvents_WsListItems_ReasonId",
                    column: x => x.ReasonId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsWellEvents_WsListItems_StatusId",
                    column: x => x.StatusId,
                    principalTable: "WsListItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsWellEvents_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "WsWellEventDays",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WorkDate = table.Column<DateOnly>(type: "date", nullable: false),
                Hours = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                Narrative = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsWellEventDays", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsWellEventDays_WsWellEvents_WellEventId",
                    column: x => x.WellEventId,
                    principalTable: "WsWellEvents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsWellEventDays_WellEventId_WorkDate",
            table: "WsWellEventDays",
            columns: new[] { "WellEventId", "WorkDate" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WsWellEvents_ReasonId",
            table: "WsWellEvents",
            column: "ReasonId");

        migrationBuilder.CreateIndex(
            name: "IX_WsWellEvents_StatusId",
            table: "WsWellEvents",
            column: "StatusId");

        migrationBuilder.CreateIndex(
            name: "IX_WsWellEvents_TenantId_DownFrom_BackOn",
            table: "WsWellEvents",
            columns: new[] { "TenantId", "DownFrom", "BackOn" });

        migrationBuilder.CreateIndex(
            name: "IX_WsWellEvents_WellId_Date",
            table: "WsWellEvents",
            columns: new[] { "WellId", "Date" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WsWellEventDays");

        migrationBuilder.DropTable(
            name: "WsWellEvents");
    }
}
