using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using WellheadDynamics.WellStrap.Gauging;
using Xunit;

namespace WellheadDynamics.WellStrap.Domain.Gauging;

public class TankTableTests
{
    private static readonly List<StrapRow> Rows = new() { new(60, 100, 1.6m), new(120, 200, 1.7m) };

    [Fact]
    public void Without_a_table_barrels_are_height_times_the_factor()
    {
        TankTable.Barrels(150.25m, 1.67m, null).ShouldBe(250.9175m);
    }

    [Fact]
    public void At_a_row_the_rows_barrels_are_used()
    {
        TankTable.Barrels(60, 9.99m, Rows).ShouldBe(100);
        TankTable.Barrels(120, 9.99m, Rows).ShouldBe(200);
    }

    [Fact]
    public void Between_rows_it_backs_off_from_the_row_above()
    {
        TankTable.Barrels(90, 9.99m, Rows).ShouldBe(200 - 30 * 1.7m);
    }

    [Fact]
    public void A_gauge_below_the_first_row_backs_off_from_that_row()
    {
        TankTable.Barrels(30, 9.99m, Rows).ShouldBe(100 - 30 * 1.6m);
    }

    [Fact]
    public void Above_the_top_row_it_adds_from_the_top_row()
    {
        TankTable.Barrels(130, 9.99m, Rows).ShouldBe(200 + 10 * 1.7m);
    }

    [Fact]
    public void A_single_row_table_works_above_and_below()
    {
        var one = new List<StrapRow> { new(100, 167, 1.67m) };
        TankTable.Barrels(90, 9.99m, one).ShouldBe(167 - 16.7m);
        TankTable.Barrels(110, 9.99m, one).ShouldBe(167 + 16.7m);
        TankTable.Barrels(0, 9.99m, one).ShouldBe(0);
    }

    [Fact]
    public void Rows_in_any_order_give_the_same_answer()
    {
        TankTable.Barrels(90, 9.99m, Rows.AsEnumerable().Reverse().ToList()).ShouldBe(149);
        TankTable.Barrels(130, 9.99m, Rows.AsEnumerable().Reverse().ToList()).ShouldBe(217);
    }

    [Fact]
    public void An_empty_table_falls_back_to_the_factor()
    {
        TankTable.Barrels(100, 1.67m, new List<StrapRow>()).ShouldBe(167);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(0.25, true)]
    [InlineData(150.75, true)]
    [InlineData(600, true)]
    [InlineData(-0.25, false)]
    [InlineData(600.25, false)]
    [InlineData(12.1, false)]
    public void Heights_are_valid_from_0_to_600_in_quarter_inches(double height, bool valid)
    {
        TankTable.IsValidHeight((decimal)height).ShouldBe(valid);
    }
}

public class GaugingMathTests
{
    private static readonly DateOnly First = new(2026, 11, 1);

    [Fact]
    public void Consecutive_days_give_one_measured_value()
    {
        GaugingMath.Interpolate(new(First, 100), new(First.AddDays(1), 120.456m))
            .ShouldBe(new[] { new DailyValue(First.AddDays(1), 120.46m, false, 1) });
    }

    [Fact]
    public void A_three_day_gap_gives_two_estimates_and_a_measured_day()
    {
        GaugingMath.Interpolate(new(First, 100), new(First.AddDays(3), 160)).ShouldBe(new[]
        {
            new DailyValue(First.AddDays(1), 120, true, 1),
            new DailyValue(First.AddDays(2), 140, true, 1),
            new DailyValue(First.AddDays(3), 160, false, 3)
        });
    }

    [Fact]
    public void A_falling_tank_is_estimated_on_the_way_down()
    {
        GaugingMath.Interpolate(new(First, 300), new(First.AddDays(2), 100)).Select(x => x.Value).ShouldBe(new[] { 200m, 100m });
    }

    [Fact]
    public void Spreading_a_volume_over_three_days_keeps_the_total()
    {
        var days = GaugingMath.Spread(First, First.AddDays(3), 100).ToList();
        days.Select(x => x.Value).ShouldBe(new[] { 33.33m, 33.33m, 33.34m });
        days.Select(x => x.Date).ShouldBe(new[] { First.AddDays(1), First.AddDays(2), First.AddDays(3) });
        days.All(x => x.IsEstimated).ShouldBeTrue();
        days.Select(x => x.DaysCovered).ShouldBe(new[] { 1, 1, 3 });
        days.Sum(x => x.Value).ShouldBe(100);
    }

    [Fact]
    public void Spreading_a_negative_volume_keeps_the_total_too()
    {
        GaugingMath.Spread(First, First.AddDays(3), -10).Sum(x => x.Value).ShouldBe(-10);
    }

    [Fact]
    public void Spreading_over_one_day_is_not_an_estimate()
    {
        GaugingMath.Spread(First, First.AddDays(1), 41.257m).ShouldBe(new[] { new DailyValue(First.AddDays(1), 41.26m, false, 1) });
    }

    [Fact]
    public void Rounding_is_to_cents_away_from_zero()
    {
        GaugingMath.Round(1.005m).ShouldBe(1.01m);
        GaugingMath.Round(-1.005m).ShouldBe(-1.01m);
        GaugingMath.Round(2.004m).ShouldBe(2.00m);
    }

    [Fact]
    public void A_products_total_is_meters_plus_stock_change_plus_tickets_plus_direct()
    {
        new ProductParts(Stock: 220.44m, PreviousStock: 380.40m, Meters: 12, Tickets: 180, Direct: -1.5m).Total.ShouldBe(30.54m);
        new ProductParts(0, 0, 0, 0, 0).Total.ShouldBe(0);
    }
}
