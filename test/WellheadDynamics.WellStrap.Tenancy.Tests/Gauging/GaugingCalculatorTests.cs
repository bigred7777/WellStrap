using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Operators;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Gauging;

/// <summary>
/// Hand-worked examples of the stored daily volumes. Unless a test says otherwise a tank holds
/// 1.67 barrels per inch, so 100 inches is 167.00 barrels and every 10 inches is 16.70.
/// Every test ends by checking that a rebuild from the entries would change nothing.
/// </summary>
public class GaugingCalculatorTests : GaugingTestBase
{
    private async Task RunAsync(string tenantName, Func<Basics, Task> test)
    {
        var tenant = await NewTenantAsync(tenantName);
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await test(b);
            (await Calculator.MatchesRebuildAsync(b.BatteryId)).ShouldBeTrue("a rebuild from the entries would change the stored volumes");
        });
    }

    private async Task<Guid> OilTankAsync(Basics b, string name = "1", decimal factor = 1.67m) =>
        (await AddTankAsync(b.BatteryId, name, TankProduct.Oil, factor)).Id;

    [Fact]
    public Task One_tank_gauged_two_days_running_gives_the_stock_change_as_oil() => RunAsync("calc-two", async b =>
    {
        var tank = await OilTankAsync(b);
        await GaugeAsync(tank, 2, 120);
        await GaugeAsync(tank, 1, 132);

        var tankDay = (await TankDayAsync(tank, 1))!;
        tankDay.Volume.ShouldBe(220.44m);
        tankDay.IsEstimated.ShouldBeFalse();
        tankDay.DaysCovered.ShouldBe(1);
        tankDay.BatteryId.ShouldBe(b.BatteryId);

        var day = (await ProductionAsync(b.BatteryId, 1))!;
        day.Oil.ShouldBe(20.04m);
        day.OilStock.ShouldBe(220.44m);
        day.OilPreviousStock.ShouldBe(200.40m);
        day.OilMeters.ShouldBe(0);
        day.OilTickets.ShouldBe(0);
        day.OilDirect.ShouldBe(0);
        day.Water.ShouldBe(0);
        day.Gas.ShouldBe(0);
        day.IsOilEstimated.ShouldBeFalse();
        (await ProductionAsync(b.BatteryId, 0)).ShouldBeNull();
    });

    [Fact]
    public Task The_first_gauge_of_a_tank_is_opening_stock_not_production() => RunAsync("calc-first", async b =>
    {
        var one = await OilTankAsync(b);
        await GaugeAsync(one, 2, 120);
        var first = (await ProductionAsync(b.BatteryId, 2))!;
        first.Oil.ShouldBe(0);
        first.OilStock.ShouldBe(0);
        first.OilPreviousStock.ShouldBe(0);

        // A second tank that starts being gauged a day later adds nothing on its first day either.
        var two = await OilTankAsync(b, "2");
        await GaugeAsync(one, 1, 132);
        await GaugeAsync(two, 1, 60);
        var second = (await ProductionAsync(b.BatteryId, 1))!;
        second.Oil.ShouldBe(20.04m);
        second.OilStock.ShouldBe(220.44m);

        await GaugeAsync(one, 0, 132);
        await GaugeAsync(two, 0, 70);
        (await ProductionAsync(b.BatteryId, 0))!.Oil.ShouldBe(16.70m);
    });

    [Fact]
    public Task Water_in_oil_moves_from_oil_to_water() => RunAsync("calc-wio", async b =>
    {
        var tank = await OilTankAsync(b);
        await GaugeAsync(tank, 2, 120);
        await GaugeAsync(tank, 1, 132, waterInOil: 5);

        var day = (await ProductionAsync(b.BatteryId, 1))!;
        day.Oil.ShouldBe(15.04m);
        day.OilStock.ShouldBe(215.44m);
        day.Water.ShouldBe(5);
        day.WaterStock.ShouldBe(5);
        day.WaterPreviousStock.ShouldBe(0);
        (await TankDayAsync(tank, 1))!.WaterInOil.ShouldBe(5);
    });

    [Fact]
    public Task A_water_tank_counts_toward_water() => RunAsync("calc-water", async b =>
    {
        var tank = (await AddTankAsync(b.BatteryId, "Water", TankProduct.Water)).Id;
        await GaugeAsync(tank, 2, 60);
        await GaugeAsync(tank, 1, 72);

        var day = (await ProductionAsync(b.BatteryId, 1))!;
        day.Water.ShouldBe(20.04m);
        day.WaterStock.ShouldBe(120.24m);
        day.WaterPreviousStock.ShouldBe(100.20m);
        day.Oil.ShouldBe(0);
    });

    [Fact]
    public Task A_run_ticket_adds_back_what_was_hauled() => RunAsync("calc-ticket", async b =>
    {
        var oil = await OilTankAsync(b, factor: 2);
        var water = (await AddTankAsync(b.BatteryId, "Water", TankProduct.Water, 2)).Id;
        await GaugeAsync(oil, 2, 100);
        await GaugeAsync(water, 2, 50);

        // 160 barrels less in the oil tank, but 180 were hauled: the wells made 20.
        await GaugeAsync(oil, 1, 20);
        await GaugeAsync(water, 1, 10);
        var first = await TicketAsync(oil, 1, new TicketValues("T1", Barrels: 100));
        await TicketAsync(oil, 1, new TicketValues("T2", Barrels: 80));
        await TicketAsync(water, 1, new TicketValues("W1", Barrels: 90));

        var day = (await ProductionAsync(b.BatteryId, 1))!;
        day.OilStock.ShouldBe(40);
        day.OilPreviousStock.ShouldBe(200);
        day.OilTickets.ShouldBe(180);
        day.Oil.ShouldBe(20);
        day.WaterTickets.ShouldBe(90);
        day.Water.ShouldBe(10);

        // Removing a ticket takes it back out.
        await Entries.RemoveTicketAsync(await BatteryAsync(b.BatteryId), first, true);
        await Calculator.BatteryDayChangedAsync(b.BatteryId, Day(1));
        (await ProductionAsync(b.BatteryId, 1))!.Oil.ShouldBe(-80);
    });

    [Fact]
    public Task A_ticket_from_heights_uses_the_tank_table_on_its_date() => RunAsync("calc-ticketheights", async b =>
    {
        var tank = await OilTankAsync(b, factor: 2);
        await Equipment.UpdateTankAsync(b.BatteryId, tank, new SaveTankDto { Name = "1", BarrelsPerInch = 2, UsesStrapTable = true });
        await Equipment.SaveStrapTableAsync(b.BatteryId, tank, new SaveStrapTableDto
        {
            EffectiveDate = Day(5),
            Rows = { new StrapRowDto { Height = 100, Barrels = 150, BarrelsPerInch = 1.5m } }
        });

        // Before the table: 40 inches at 2 barrels. Under it: 150 at 100 inches, 90 at 60.
        await TicketAsync(tank, 8, new TicketValues("T1", OpeningHeight: 100, ClosingHeight: 60));
        await TicketAsync(tank, 3, new TicketValues("T2", OpeningHeight: 100, ClosingHeight: 60));

        (await ProductionAsync(b.BatteryId, 8))!.OilTickets.ShouldBe(80);
        (await ProductionAsync(b.BatteryId, 8))!.Oil.ShouldBe(80);
        (await ProductionAsync(b.BatteryId, 3))!.OilTickets.ShouldBe(60);
    });

    [Fact]
    public Task Counted_meters_add_and_deducted_meters_subtract() => RunAsync("calc-meters", async b =>
    {
        var sales = (await AddMeterAsync(b.BatteryId, "Gas sales")).Id;
        var bought = (await AddMeterAsync(b.BatteryId, "Fuel bought", MeterProduct.Gas, MeterCounts.Deducted)).Id;
        var lact = (await AddMeterAsync(b.BatteryId, "LACT", MeterProduct.Oil)).Id;
        var trucked = (await AddMeterAsync(b.BatteryId, "Water trucked in", MeterProduct.Water, MeterCounts.Deducted)).Id;
        foreach (var (meter, before, after) in new[] { (sales, 1000m, 1189m), (bought, 500m, 520m), (lact, 100m, 150.5m), (trucked, 0m, 30m) })
        {
            await ReadAsync(meter, 2, before);
            await ReadAsync(meter, 1, after);
        }

        var day = (await ProductionAsync(b.BatteryId, 1))!;
        day.GasMeters.ShouldBe(169);
        day.Gas.ShouldBe(169);
        day.OilMeters.ShouldBe(50.5m);
        day.Oil.ShouldBe(50.5m);
        day.WaterMeters.ShouldBe(-30);
        day.Water.ShouldBe(-30);
        (await MeterDayAsync(sales, 1))!.Volume.ShouldBe(189);
        (await MeterDayAsync(bought, 1))!.Volume.ShouldBe(20);
    });

    [Fact]
    public Task A_meters_first_reading_gives_only_its_adjustment() => RunAsync("calc-firstreading", async b =>
    {
        var meter = (await AddMeterAsync(b.BatteryId, "Gas sales")).Id;
        await ReadAsync(meter, 2, 184220, adjustment: 12);
        (await ProductionAsync(b.BatteryId, 2))!.Gas.ShouldBe(12);

        // A later reading with an adjustment: the difference plus the adjustment.
        await ReadAsync(meter, 1, 184409, adjustment: -9);
        (await ProductionAsync(b.BatteryId, 1))!.Gas.ShouldBe(180);

        // A replaced meter starts low; the adjustment makes the day good.
        await ReadAsync(meter, 0, 40, adjustment: 184409 + 150);
        (await ProductionAsync(b.BatteryId, 0))!.Gas.ShouldBe(190);
    });

    [Fact]
    public Task A_direct_entry_is_added_to_each_product() => RunAsync("calc-direct", async b =>
    {
        await DirectAsync(b.BatteryId, 1, 23, 5, 310);
        var only = (await ProductionAsync(b.BatteryId, 1))!;
        (only.Oil, only.Water, only.Gas).ShouldBe((23m, 5m, 310m));
        (only.OilDirect, only.WaterDirect, only.GasDirect).ShouldBe((23m, 5m, 310m));

        // On a battery with tanks it is a correction on top of the rest.
        var tank = await OilTankAsync(b);
        await GaugeAsync(tank, 2, 120);
        await GaugeAsync(tank, 1, 132);
        await DirectAsync(b.BatteryId, 1, -0.04m, 0, 0);
        (await ProductionAsync(b.BatteryId, 1))!.Oil.ShouldBe(20);

        await Entries.RemoveDirectAsync(await BatteryAsync(b.BatteryId), Day(1), true);
        await Calculator.BatteryDayChangedAsync(b.BatteryId, Day(1));
        (await ProductionAsync(b.BatteryId, 1))!.Oil.ShouldBe(20.04m);
    });

    [Fact]
    public Task An_other_tank_and_an_other_meter_count_toward_nothing() => RunAsync("calc-other", async b =>
    {
        var chemical = (await AddTankAsync(b.BatteryId, "Chemical", TankProduct.Other)).Id;
        var power = (await AddMeterAsync(b.BatteryId, "Power", MeterProduct.Other)).Id;
        var check = (await AddMeterAsync(b.BatteryId, "Check", MeterProduct.Gas, MeterCounts.NotCounted)).Id;
        await GaugeAsync(chemical, 2, 40);
        await GaugeAsync(chemical, 1, 30);
        await TicketAsync(chemical, 1, new TicketValues("C1", Barrels: 5));
        foreach (var meter in new[] { power, check })
        {
            await ReadAsync(meter, 2, 100);
            await ReadAsync(meter, 1, 250);
        }

        // The day has a row, because things were entered, and every figure on it is zero.
        var day = (await ProductionAsync(b.BatteryId, 1))!;
        (day.Oil, day.Water, day.Gas).ShouldBe((0m, 0m, 0m));
        (await TankDayAsync(chemical, 1))!.Volume.ShouldBe(50.1m);
        (await MeterDayAsync(check, 1))!.Volume.ShouldBe(150);
    });

    [Fact]
    public Task A_missed_day_is_estimated_and_the_two_days_share_the_change() => RunAsync("calc-missed", async b =>
    {
        var tank = await OilTankAsync(b);
        await GaugeAsync(tank, 4, 110);
        await GaugeAsync(tank, 3, 120);
        await GaugeAsync(tank, 1, 132);

        var missed = (await TankDayAsync(tank, 2))!;
        missed.Volume.ShouldBe(210.42m);
        missed.IsEstimated.ShouldBeTrue();
        var gauged = (await TankDayAsync(tank, 1))!;
        gauged.IsEstimated.ShouldBeFalse();
        gauged.DaysCovered.ShouldBe(2);

        // No spike on the day the tank was gauged again: 20.04 barrels over two days is 10.02 each.
        // Both days rest on the estimate, so both say so; the day before the gap does not.
        var day2 = (await ProductionAsync(b.BatteryId, 2))!;
        var day1 = (await ProductionAsync(b.BatteryId, 1))!;
        (day2.Oil, day2.IsOilEstimated).ShouldBe((10.02m, true));
        (day1.Oil, day1.IsOilEstimated).ShouldBe((10.02m, true));
        (await ProductionAsync(b.BatteryId, 3))!.IsOilEstimated.ShouldBeFalse();
        day1.IsWaterEstimated.ShouldBeFalse();
        day1.IsGasEstimated.ShouldBeFalse();
    });

    [Fact]
    public Task Water_in_oil_is_estimated_across_a_gap_too() => RunAsync("calc-missedwio", async b =>
    {
        var tank = await OilTankAsync(b);
        await GaugeAsync(tank, 3, 120, waterInOil: 2);
        await GaugeAsync(tank, 1, 132, waterInOil: 6);

        (await TankDayAsync(tank, 2))!.WaterInOil.ShouldBe(4);
        var day2 = (await ProductionAsync(b.BatteryId, 2))!;
        (day2.Water, day2.IsWaterEstimated).ShouldBe((2m, true));
        day2.Oil.ShouldBe(8.02m);
    });

    [Fact]
    public Task Entering_a_missing_gauge_replaces_the_estimates_on_both_sides_of_it() => RunAsync("calc-fill", async b =>
    {
        var tank = await OilTankAsync(b);
        await GaugeAsync(tank, 6, 90);
        await GaugeAsync(tank, 5, 100);
        await GaugeAsync(tank, 1, 140);
        await GaugeAsync(tank, 0, 150);
        foreach (var day in new[] { 4, 3, 2 })
        {
            (await TankDayAsync(tank, day))!.IsEstimated.ShouldBeTrue();
            (await ProductionAsync(b.BatteryId, day))!.Oil.ShouldBe(16.70m);
        }

        await GaugeAsync(tank, 3, 130);

        (await TankDayAsync(tank, 4))!.Volume.ShouldBe(192.05m);
        (await TankDayAsync(tank, 4))!.IsEstimated.ShouldBeTrue();
        (await TankDayAsync(tank, 3))!.Volume.ShouldBe(217.10m);
        (await TankDayAsync(tank, 3))!.IsEstimated.ShouldBeFalse();
        (await TankDayAsync(tank, 3))!.DaysCovered.ShouldBe(2);
        (await TankDayAsync(tank, 2))!.Volume.ShouldBe(225.45m);
        (await TankDayAsync(tank, 1))!.DaysCovered.ShouldBe(2);

        var oil = new Dictionary<int, (decimal, bool)>();
        foreach (var day in new[] { 5, 4, 3, 2, 1, 0 })
        {
            var row = (await ProductionAsync(b.BatteryId, day))!;
            oil[day] = (row.Oil, row.IsOilEstimated);
        }

        oil[5].ShouldBe((16.70m, false));
        oil[4].ShouldBe((25.05m, true));
        oil[3].ShouldBe((25.05m, true));
        oil[2].ShouldBe((8.35m, true));
        oil[1].ShouldBe((8.35m, true));
        oil[0].ShouldBe((16.70m, false));
    });

    [Fact]
    public Task Changing_a_gauge_changes_its_day_and_the_next_day_only() => RunAsync("calc-change", async b =>
    {
        var tank = await OilTankAsync(b);
        foreach (var (day, height) in new[] { (4, 100m), (3, 110m), (2, 120m), (1, 130m) })
        {
            await GaugeAsync(tank, day, height);
        }

        await GaugeAsync(tank, 3, 112);

        (await ProductionAsync(b.BatteryId, 4))!.Oil.ShouldBe(0);
        (await ProductionAsync(b.BatteryId, 3))!.Oil.ShouldBe(20.04m);
        (await ProductionAsync(b.BatteryId, 2))!.Oil.ShouldBe(13.36m);
        (await ProductionAsync(b.BatteryId, 1))!.Oil.ShouldBe(16.70m);
    });

    [Fact]
    public Task Deleting_a_gauge_in_the_middle_re_estimates_across_the_gap() => RunAsync("calc-delete", async b =>
    {
        var tank = await OilTankAsync(b);
        await GaugeAsync(tank, 3, 100);
        await GaugeAsync(tank, 2, 118);
        await GaugeAsync(tank, 1, 120);
        (await ProductionAsync(b.BatteryId, 2))!.Oil.ShouldBe(30.06m);

        await UngaugeAsync(tank, 2);

        var middle = (await TankDayAsync(tank, 2))!;
        (middle.Volume, middle.IsEstimated).ShouldBe((183.70m, true));
        (await TankDayAsync(tank, 1))!.DaysCovered.ShouldBe(2);
        var day2 = (await ProductionAsync(b.BatteryId, 2))!;
        var day1 = (await ProductionAsync(b.BatteryId, 1))!;
        (day2.Oil, day2.IsOilEstimated).ShouldBe((16.70m, true));
        (day1.Oil, day1.IsOilEstimated).ShouldBe((16.70m, true));
    });

    [Fact]
    public Task Deleting_the_last_entry_of_a_day_removes_the_battery_row() => RunAsync("calc-deletelast", async b =>
    {
        var tank = await OilTankAsync(b);
        var meter = (await AddMeterAsync(b.BatteryId, "Gas sales")).Id;
        await GaugeAsync(tank, 2, 100);
        await GaugeAsync(tank, 1, 110);
        await ReadAsync(meter, 1, 500);

        // The gauge goes; the reading still holds the day.
        await UngaugeAsync(tank, 1);
        (await TankDayAsync(tank, 1)).ShouldBeNull();
        (await ProductionAsync(b.BatteryId, 1))!.Oil.ShouldBe(0);

        await UnreadAsync(meter, 1);
        (await MeterDayAsync(meter, 1)).ShouldBeNull();
        (await ProductionAsync(b.BatteryId, 1)).ShouldBeNull();
        (await ProductionAsync(b.BatteryId, 2)).ShouldNotBeNull();

        // Deleting the first gauge of a tank makes the next one its opening stock.
        await GaugeAsync(tank, 0, 130);
        (await ProductionAsync(b.BatteryId, 1))!.Oil.ShouldBe(25.05m);
        await UngaugeAsync(tank, 2);
        (await TankDayAsync(tank, 2)).ShouldBeNull();
        (await TankDayAsync(tank, 1)).ShouldBeNull();
        (await ProductionAsync(b.BatteryId, 2)).ShouldBeNull();
        (await ProductionAsync(b.BatteryId, 1)).ShouldBeNull();
        (await ProductionAsync(b.BatteryId, 0))!.Oil.ShouldBe(0);
        (await GetRequiredService<IRepository<TankDailyVolume, Guid>>().GetCountAsync()).ShouldBe(1);
    });

    [Fact]
    public Task A_meter_gap_spreads_the_volume_and_marks_each_day_estimated() => RunAsync("calc-metergap", async b =>
    {
        var meter = (await AddMeterAsync(b.BatteryId, "Gas sales")).Id;
        await ReadAsync(meter, 5, 900);
        await ReadAsync(meter, 4, 1000);
        await ReadAsync(meter, 1, 1301);

        (await MeterDayAsync(meter, 3))!.Volume.ShouldBe(100.33m);
        (await MeterDayAsync(meter, 2))!.Volume.ShouldBe(100.33m);
        var last = (await MeterDayAsync(meter, 1))!;
        (last.Volume, last.IsEstimated, last.DaysCovered).ShouldBe((100.34m, true, 3));
        foreach (var day in new[] { 3, 2, 1 })
        {
            (await ProductionAsync(b.BatteryId, day))!.IsGasEstimated.ShouldBeTrue();
        }

        (await ProductionAsync(b.BatteryId, 4))!.IsGasEstimated.ShouldBeFalse();
        (await ProductionAsync(b.BatteryId, 4))!.Gas.ShouldBe(100);

        // Reading the meter on a missed day splits the gap; the days that follow are shared again.
        await ReadAsync(meter, 3, 1050);
        var filled = (await MeterDayAsync(meter, 3))!;
        (filled.Volume, filled.IsEstimated).ShouldBe((50m, false));
        (await MeterDayAsync(meter, 2))!.Volume.ShouldBe(125.5m);
        (await MeterDayAsync(meter, 1))!.Volume.ShouldBe(125.5m);

        // Removing the first reading leaves the next as the first: its adjustment only.
        await UnreadAsync(meter, 5);
        (await MeterDayAsync(meter, 5)).ShouldBeNull();
        (await MeterDayAsync(meter, 4))!.Volume.ShouldBe(0);
    });

    [Fact]
    public Task Changing_a_tank_factor_recalculates_from_its_date_and_skips_closed_days() => RunAsync("calc-factor", async b =>
    {
        var tank = await OilTankAsync(b);
        foreach (var (day, height) in new[] { (6, 100m), (5, 110m), (4, 120m), (3, 130m), (2, 140m), (1, 150m) })
        {
            await GaugeAsync(tank, day, height);
        }

        var batteries = GetRequiredService<IRepository<Battery, Guid>>();
        var battery = await BatteryAsync(b.BatteryId);
        battery.ClosedThrough = Day(4);
        await batteries.UpdateAsync(battery, autoSave: true);

        await Equipment.UpdateTankAsync(b.BatteryId, tank, new SaveTankDto { Name = "1", BarrelsPerInch = 2 });
        await Calculator.TankTableChangedAsync(tank, null);

        (await TankDayAsync(tank, 6))!.Volume.ShouldBe(167.00m);
        (await TankDayAsync(tank, 4))!.Volume.ShouldBe(200.40m);
        (await TankDayAsync(tank, 3))!.Volume.ShouldBe(260);
        (await TankDayAsync(tank, 1))!.Volume.ShouldBe(300);
        (await ProductionAsync(b.BatteryId, 5))!.Oil.ShouldBe(16.70m);
        (await ProductionAsync(b.BatteryId, 4))!.Oil.ShouldBe(16.70m);

        // The first open day starts from the closed day's stock as it was stored.
        (await ProductionAsync(b.BatteryId, 3))!.Oil.ShouldBe(59.60m);
        (await ProductionAsync(b.BatteryId, 2))!.Oil.ShouldBe(20);

        // A rebuild leaves the closed days alone as well.
        (await Calculator.RebuildBatteryAsync(b.BatteryId)).ShouldBe(0);
        (await TankDayAsync(tank, 4))!.Volume.ShouldBe(200.40m);

        // Once the period is opened again, a rebuild brings those days up to the new factor.
        battery.ClosedThrough = null;
        await batteries.UpdateAsync(battery, autoSave: true);
        (await Calculator.MatchesRebuildAsync(b.BatteryId)).ShouldBeFalse();
        (await Calculator.RebuildBatteryAsync(b.BatteryId)).ShouldBeGreaterThan(0);
        (await TankDayAsync(tank, 4))!.Volume.ShouldBe(240);
        (await ProductionAsync(b.BatteryId, 3))!.Oil.ShouldBe(20);
    });

    [Fact]
    public Task A_new_strap_table_applies_from_its_effective_date() => RunAsync("calc-strap", async b =>
    {
        var tank = await OilTankAsync(b, factor: 2);
        await Equipment.UpdateTankAsync(b.BatteryId, tank, new SaveTankDto { Name = "1", BarrelsPerInch = 2, UsesStrapTable = true });
        foreach (var day in new[] { 4, 3, 2, 1 })
        {
            await GaugeAsync(tank, day, 100);
        }

        await Equipment.SaveStrapTableAsync(b.BatteryId, tank, new SaveStrapTableDto
        {
            EffectiveDate = Day(2),
            Rows = { new StrapRowDto { Height = 100, Barrels = 150, BarrelsPerInch = 1.5m } }
        });
        await Calculator.TankTableChangedAsync(tank, Day(2));

        (await TankDayAsync(tank, 3))!.Volume.ShouldBe(200);
        (await TankDayAsync(tank, 2))!.Volume.ShouldBe(150);
        (await TankDayAsync(tank, 1))!.Volume.ShouldBe(150);
        (await ProductionAsync(b.BatteryId, 3))!.Oil.ShouldBe(0);
        (await ProductionAsync(b.BatteryId, 2))!.Oil.ShouldBe(-50);
        (await ProductionAsync(b.BatteryId, 1))!.Oil.ShouldBe(0);
    });

    [Fact]
    public Task Negative_production_is_stored_as_it_is() => RunAsync("calc-negative", async b =>
    {
        var tank = await OilTankAsync(b);
        await GaugeAsync(tank, 2, 120);
        await GaugeAsync(tank, 1, 110);
        (await ProductionAsync(b.BatteryId, 1))!.Oil.ShouldBe(-16.70m);
    });

    [Fact]
    public Task A_meter_that_stops_counting_changes_the_batterys_days() => RunAsync("calc-metersettings", async b =>
    {
        var meter = (await AddMeterAsync(b.BatteryId, "Gas sales")).Id;
        await ReadAsync(meter, 2, 1000);
        await ReadAsync(meter, 1, 1189);
        await Equipment.UpdateMeterAsync(b.BatteryId, meter, new SaveMeterDto { Name = "Gas sales", Counts = MeterCounts.Deducted });
        await Calculator.MeterSettingsChangedAsync(meter);
        (await ProductionAsync(b.BatteryId, 1))!.Gas.ShouldBe(-189);
    });

    [Fact]
    public Task A_rebuild_puts_right_what_was_tampered_with() => RunAsync("calc-rebuild", async b =>
    {
        var tank = await OilTankAsync(b);
        await GaugeAsync(tank, 2, 120);
        await GaugeAsync(tank, 1, 132);
        var production = GetRequiredService<IRepository<BatteryDailyProduction, Guid>>();
        var volumes = GetRequiredService<IRepository<TankDailyVolume, Guid>>();
        await production.DeleteAsync((await ProductionAsync(b.BatteryId, 1))!, autoSave: true);
        await volumes.DeleteAsync((await TankDayAsync(tank, 2))!, autoSave: true);
        (await Calculator.MatchesRebuildAsync(b.BatteryId)).ShouldBeFalse();

        // One tank day back, and both battery days differ (one missing, one that had lost its yesterday).
        (await Calculator.RebuildBatteryAsync(b.BatteryId)).ShouldBe(2);
        (await ProductionAsync(b.BatteryId, 1))!.Oil.ShouldBe(20.04m);
        (await Calculator.RebuildBatteryAsync(b.BatteryId)).ShouldBe(0);
    });

    [Fact]
    public Task A_rebuild_after_a_run_of_mixed_saves_changes_nothing() => RunAsync("calc-mixed", async b =>
    {
        var tanks = new[]
        {
            await OilTankAsync(b), await OilTankAsync(b, "2"), (await AddTankAsync(b.BatteryId, "Water", TankProduct.Water)).Id
        };
        var meters = new[]
        {
            (await AddMeterAsync(b.BatteryId, "Gas sales")).Id,
            (await AddMeterAsync(b.BatteryId, "Fuel", MeterProduct.Gas, MeterCounts.Deducted)).Id
        };
        var random = new Random(20261208);
        var tickets = new List<RunTicket>();
        var battery = await BatteryAsync(b.BatteryId);

        for (var step = 0; step < 60; step++)
        {
            var day = random.Next(0, 12);
            switch (random.Next(0, 8))
            {
                case 0 or 1 or 2:
                    await GaugeAsync(tanks[random.Next(3)], day, random.Next(0, 800) / 4m, 0);
                    break;
                case 3:
                    await UngaugeAsync(tanks[random.Next(3)], day);
                    break;
                case 4:
                    await ReadAsync(meters[random.Next(2)], day, random.Next(0, 5000), random.Next(-20, 20));
                    break;
                case 5:
                    await UnreadAsync(meters[random.Next(2)], day);
                    break;
                case 6:
                    if (tickets.Count > 2)
                    {
                        var gone = tickets[random.Next(tickets.Count)];
                        tickets.Remove(gone);
                        await Entries.RemoveTicketAsync(battery, gone, true);
                        await Calculator.BatteryDayChangedAsync(b.BatteryId, gone.Date);
                    }
                    else
                    {
                        tickets.Add(await TicketAsync(tanks[random.Next(3)], day, new TicketValues($"T{step}", Barrels: random.Next(50, 200))));
                    }

                    break;
                default:
                    await DirectAsync(b.BatteryId, day, random.Next(-5, 5), random.Next(0, 3), random.Next(0, 50));
                    break;
            }

            (await Calculator.MatchesRebuildAsync(b.BatteryId)).ShouldBeTrue($"after step {step}");
        }

        (await GetRequiredService<IRepository<BatteryDailyProduction, Guid>>().GetCountAsync()).ShouldBeGreaterThan(5);
        (await Calculator.MatchesRebuildAsync(b.Battery2Id)).ShouldBeTrue();
    });

    [Fact]
    public async Task Results_of_one_tenant_are_not_visible_from_another()
    {
        var one = await NewTenantAsync("calc-iso-one");
        var two = await NewTenantAsync("calc-iso-two");
        await InTenantAsync(one, async () =>
        {
            var b = await SeedBasicsAsync();
            var tank = (await AddTankAsync(b.BatteryId, "1")).Id;
            await GaugeAsync(tank, 2, 120);
            await GaugeAsync(tank, 1, 132);
            (await GetRequiredService<IRepository<BatteryDailyProduction, Guid>>().GetCountAsync()).ShouldBe(2);
        });
        await InTenantAsync(two, async () =>
        {
            (await GetRequiredService<IRepository<BatteryDailyProduction, Guid>>().GetCountAsync()).ShouldBe(0);
            (await GetRequiredService<IRepository<TankDailyVolume, Guid>>().GetCountAsync()).ShouldBe(0);
            (await GetRequiredService<IRepository<TankGauge, Guid>>().GetCountAsync()).ShouldBe(0);
        });
    }
}
