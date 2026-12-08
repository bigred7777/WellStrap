using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261208083230_AddSchematic : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ParentWellboreId",
            table: "WsWellbores",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Symbol",
            table: "WsPlugTypes",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "Symbol",
            table: "WsComponentTypes",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateIndex(
            name: "IX_WsWellbores_ParentWellboreId",
            table: "WsWellbores",
            column: "ParentWellboreId");

        migrationBuilder.AddForeignKey(
            name: "FK_WsWellbores_WsWellbores_ParentWellboreId",
            table: "WsWellbores",
            column: "ParentWellboreId",
            principalTable: "WsWellbores",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_WsWellbores_WsWellbores_ParentWellboreId",
            table: "WsWellbores");

        migrationBuilder.DropIndex(
            name: "IX_WsWellbores_ParentWellboreId",
            table: "WsWellbores");

        migrationBuilder.DropColumn(
            name: "ParentWellboreId",
            table: "WsWellbores");

        migrationBuilder.DropColumn(
            name: "Symbol",
            table: "WsPlugTypes");

        migrationBuilder.DropColumn(
            name: "Symbol",
            table: "WsComponentTypes");
    }
}
