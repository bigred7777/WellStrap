using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261210084945_AddEventCosts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "AfeAmount",
            table: "WsWellEvents",
            type: "decimal(12,2)",
            precision: 12,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AfeNumber",
            table: "WsWellEvents",
            type: "nvarchar(30)",
            maxLength: 30,
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ExpenseClass",
            table: "WsWellEvents",
            type: "int",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "WsEventCosts",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                WellId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                WellEventDayId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ExpenseItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                ServiceCompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Comment = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsEventCosts", x => x.Id);
                table.ForeignKey(
                    name: "FK_WsEventCosts_WsExpenseItems_ExpenseItemId",
                    column: x => x.ExpenseItemId,
                    principalTable: "WsExpenseItems",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsEventCosts_WsServiceCompanies_ServiceCompanyId",
                    column: x => x.ServiceCompanyId,
                    principalTable: "WsServiceCompanies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsEventCosts_WsWellEventDays_WellEventDayId",
                    column: x => x.WellEventDayId,
                    principalTable: "WsWellEventDays",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsEventCosts_WsWellEvents_WellEventId",
                    column: x => x.WellEventId,
                    principalTable: "WsWellEvents",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_WsEventCosts_WsWells_WellId",
                    column: x => x.WellId,
                    principalTable: "WsWells",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsWellEvents_TenantId_AfeNumber",
            table: "WsWellEvents",
            columns: new[] { "TenantId", "AfeNumber" });

        migrationBuilder.CreateIndex(
            name: "IX_WsEventCosts_ExpenseItemId",
            table: "WsEventCosts",
            column: "ExpenseItemId");

        migrationBuilder.CreateIndex(
            name: "IX_WsEventCosts_ServiceCompanyId",
            table: "WsEventCosts",
            column: "ServiceCompanyId");

        migrationBuilder.CreateIndex(
            name: "IX_WsEventCosts_WellEventDayId",
            table: "WsEventCosts",
            column: "WellEventDayId");

        migrationBuilder.CreateIndex(
            name: "IX_WsEventCosts_WellEventId",
            table: "WsEventCosts",
            column: "WellEventId");

        migrationBuilder.CreateIndex(
            name: "IX_WsEventCosts_WellId",
            table: "WsEventCosts",
            column: "WellId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "WsEventCosts");

        migrationBuilder.DropIndex(
            name: "IX_WsWellEvents_TenantId_AfeNumber",
            table: "WsWellEvents");

        migrationBuilder.DropColumn(
            name: "AfeAmount",
            table: "WsWellEvents");

        migrationBuilder.DropColumn(
            name: "AfeNumber",
            table: "WsWellEvents");

        migrationBuilder.DropColumn(
            name: "ExpenseClass",
            table: "WsWellEvents");
    }
}
