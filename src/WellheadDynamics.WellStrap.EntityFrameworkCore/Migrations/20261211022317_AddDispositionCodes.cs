using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261211022317_AddDispositionCodes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "GasDispositionCodeId",
            table: "WsListItems",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "OilDispositionCodeId",
            table: "WsListItems",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RegulatoryDistrict",
            table: "WsLeases",
            type: "nvarchar(10)",
            maxLength: 10,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ComminglePermit",
            table: "WsBatteries",
            type: "nvarchar(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "WsDispositionCodes",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Product = table.Column<int>(type: "int", nullable: false),
                Code = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                TakesDirectEntry = table.Column<bool>(type: "bit", nullable: false),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WsDispositionCodes", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_WsListItems_GasDispositionCodeId",
            table: "WsListItems",
            column: "GasDispositionCodeId");

        migrationBuilder.CreateIndex(
            name: "IX_WsListItems_OilDispositionCodeId",
            table: "WsListItems",
            column: "OilDispositionCodeId");

        migrationBuilder.CreateIndex(
            name: "IX_WsDispositionCodes_TenantId_Product_Code",
            table: "WsDispositionCodes",
            columns: new[] { "TenantId", "Product", "Code" },
            unique: true,
            filter: "[TenantId] IS NOT NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_WsListItems_WsDispositionCodes_GasDispositionCodeId",
            table: "WsListItems",
            column: "GasDispositionCodeId",
            principalTable: "WsDispositionCodes",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_WsListItems_WsDispositionCodes_OilDispositionCodeId",
            table: "WsListItems",
            column: "OilDispositionCodeId",
            principalTable: "WsDispositionCodes",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_WsListItems_WsDispositionCodes_GasDispositionCodeId",
            table: "WsListItems");

        migrationBuilder.DropForeignKey(
            name: "FK_WsListItems_WsDispositionCodes_OilDispositionCodeId",
            table: "WsListItems");

        migrationBuilder.DropTable(
            name: "WsDispositionCodes");

        migrationBuilder.DropIndex(
            name: "IX_WsListItems_GasDispositionCodeId",
            table: "WsListItems");

        migrationBuilder.DropIndex(
            name: "IX_WsListItems_OilDispositionCodeId",
            table: "WsListItems");

        migrationBuilder.DropColumn(
            name: "GasDispositionCodeId",
            table: "WsListItems");

        migrationBuilder.DropColumn(
            name: "OilDispositionCodeId",
            table: "WsListItems");

        migrationBuilder.DropColumn(
            name: "RegulatoryDistrict",
            table: "WsLeases");

        migrationBuilder.DropColumn(
            name: "ComminglePermit",
            table: "WsBatteries");
    }
}
