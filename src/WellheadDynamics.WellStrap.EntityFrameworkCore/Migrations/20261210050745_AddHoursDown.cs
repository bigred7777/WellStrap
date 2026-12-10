using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WellheadDynamics.WellStrap.Migrations;

/// <inheritdoc />
public partial class _20261210050745_AddHoursDown : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "HoursDown",
            table: "WsWellDailyAllocations",
            type: "decimal(4,2)",
            precision: 4,
            scale: 2,
            nullable: false,
            defaultValue: 0m);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "HoursDown",
            table: "WsWellDailyAllocations");
    }
}
