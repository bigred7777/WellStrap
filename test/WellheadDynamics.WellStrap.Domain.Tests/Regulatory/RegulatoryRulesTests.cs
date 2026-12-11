using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Regulatory;

public class RegulatoryRulesTests
{
    private static readonly Guid Truck = Guid.NewGuid(), Pipeline = Guid.NewGuid(), Fuel = Guid.NewGuid(), Line = Guid.NewGuid(), Plant = Guid.NewGuid();
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();

    private static DateOnly D(int day) => new(2026, 3, day);

    private static DayDisposition Oil(Guid? code, decimal volume, DispositionSource source = DispositionSource.Ticket) => new(true, code, source, volume);

    private static DayDisposition Gas(Guid? code, decimal volume, DispositionSource source = DispositionSource.Meter) => new(false, code, source, volume);

    private static RegulatoryBatteryDay Day(int day, decimal previous, decimal stock, params DayDisposition[] dispositions) => new(D(day), stock, previous, dispositions);

    private static RegulatoryWellDay Well(int day, string? id, Guid completion, decimal oil, decimal gas, decimal? oilShare, decimal? gasShare = null, bool hidden = false) =>
        new(D(day), id, completion, oil, gas, oilShare, gasShare, hidden);

    private static void Balances(IEnumerable<RegulatoryLine> lines)
    {
        foreach (var line in lines)
        {
            Math.Abs(line.OilOpening + line.OilProduction - line.OilDispositions - line.OilNoCode - line.OilClosing).ShouldBeLessThan(0.0001m, line.RegulatoryId ?? line.Kind.ToString());
        }
    }

    [Fact]
    public void Key_takes_the_first_id_that_is_not_blank()
    {
        RegulatoryRules.Key(" 08412 ", "W", "L").ShouldBe("08412");
        RegulatoryRules.Key(" ", "W-1 ", "L").ShouldBe("W-1");
        RegulatoryRules.Key(null, "", "L").ShouldBe("L");
        RegulatoryRules.Key(null, null, "  ").ShouldBeNull();
    }

    [Fact]
    public void One_lease_on_a_battery_gets_everything_and_balances()
    {
        // Day 1: stock 400 to 460, nothing hauled: 60 made. Day 2: stock 460 to 300 with 180 hauled: 20 made.
        var lines = RegulatoryRules.Lines(
            400,
            new[] { Day(1, 400, 460), Day(2, 460, 300, Oil(Truck, 180)) },
            new[] { Well(1, "08412", A, 60, 0, 1), Well(2, "08412", A, 20, 0, 1) });

        var line = lines.Single();
        (line.Kind, line.RegulatoryId, line.OilOpening, line.OilProduction, line.OilDispositions, line.OilNoCode, line.OilClosing).ShouldBe((LineKind.Id, "08412", 400m, 80m, 180m, 0m, 300m));
        line.CompletionIds.ShouldBe(new[] { A });
        line.Dispositions.Single().ShouldBe(new DispositionTotal(true, Truck, 0, 180, 0));
    }

    [Fact]
    public void Two_ids_share_each_day_by_that_days_shares()
    {
        // 100 made each day; 80 hauled on day 1 and 120 on day 2. Shares 75/25, then 50/50.
        var lines = RegulatoryRules.Lines(
            200,
            new[] { Day(1, 200, 220, Oil(Truck, 80)), Day(2, 220, 200, Oil(Truck, 120)) },
            new[]
            {
                Well(1, "111", A, 75, 0, 0.75m), Well(1, "222", B, 25, 0, 0.25m),
                Well(2, "111", A, 50, 0, 0.5m), Well(2, "222", B, 50, 0, 0.5m)
            });

        lines.Select(x => x.RegulatoryId).ShouldBe(new[] { "111", "222" });
        // Opening by the month's oil: 125 and 75 of 200.
        (lines[0].OilOpening, lines[0].OilProduction, lines[0].OilDispositions, lines[0].OilClosing).ShouldBe((125m, 125m, 120m, 130m));
        (lines[1].OilOpening, lines[1].OilProduction, lines[1].OilDispositions, lines[1].OilClosing).ShouldBe((75m, 75m, 80m, 70m));
        Balances(lines);
        lines.Sum(x => x.OilClosing).ShouldBe(200m);
    }

    [Fact]
    public void A_deducted_meter_is_a_negative_disposition_and_the_line_still_balances()
    {
        // 150 through the sales meter, of which 30 was oil brought in: 120 made, stock unchanged.
        var lines = RegulatoryRules.Lines(
            50,
            new[] { Day(1, 50, 50, Oil(Pipeline, 150, DispositionSource.Meter), Oil(Truck, -30, DispositionSource.Meter)) },
            new[] { Well(1, "111", A, 120, 0, 1) });

        var line = lines.Single();
        (line.OilProduction, line.OilDispositions, line.OilClosing).ShouldBe((120m, 120m, 50m));
        line.Dispositions.Select(x => (x.CodeId, x.Meters)).ShouldBe(new[] { ((Guid?)Pipeline, 150m), (Truck, -30m) }, ignoreOrder: true);
        Balances(lines);
    }

    [Fact]
    public void Gas_meters_and_direct_entry_are_dispositions_and_equal_gas_production()
    {
        var lines = RegulatoryRules.Lines(
            0,
            new[] { Day(1, 0, 0, Gas(Fuel, 40), Gas(Line, 900), Gas(Plant, 60, DispositionSource.DirectEntry)) },
            new[] { Well(1, "111", A, 0, 750, null, 0.75m), Well(1, "222", B, 0, 250, null, 0.25m) });

        (lines[0].GasProduction, lines[0].GasDispositions, lines[0].GasNoCode).ShouldBe((750m, 750m, 0m));
        (lines[1].GasProduction, lines[1].GasDispositions).ShouldBe((250m, 250m));
        lines[1].Dispositions.Single(x => x.CodeId == Plant).ShouldBe(new DispositionTotal(false, Plant, 0, 0, 15));
        lines.Count.ShouldBe(2);
    }

    [Fact]
    public void A_day_without_allocation_goes_to_not_allocated_and_the_battery_still_adds_up()
    {
        // Day 2 has figures and nobody was allocated: 40 made, 100 hauled.
        var lines = RegulatoryRules.Lines(
            300,
            new[] { Day(1, 300, 350), Day(2, 350, 290, Oil(Truck, 100), Gas(Line, 500)) },
            new[] { Well(1, "111", A, 50, 0, 1) });

        lines.Select(x => x.Kind).ShouldBe(new[] { LineKind.Id, LineKind.NotAllocated });
        (lines[0].OilOpening, lines[0].OilProduction, lines[0].OilDispositions, lines[0].OilClosing).ShouldBe((300m, 50m, 0m, 350m));
        (lines[1].OilOpening, lines[1].OilProduction, lines[1].OilDispositions, lines[1].OilClosing).ShouldBe((0m, 40m, 100m, -60m));
        (lines[1].GasProduction, lines[1].GasDispositions).ShouldBe((500m, 500m));
        Balances(lines);
        lines.Sum(x => x.OilClosing).ShouldBe(290m);
    }

    [Fact]
    public void Opening_stock_goes_to_not_allocated_when_no_oil_was_allocated()
    {
        var lines = RegulatoryRules.Lines(120, new[] { Day(1, 120, 120, Gas(Line, 30)) }, new[] { Well(1, "111", A, 0, 30, null, 1) });

        lines.Single(x => x.Kind == LineKind.NotAllocated).OilOpening.ShouldBe(120m);
        lines.Single(x => x.Kind == LineKind.NotAllocated).OilClosing.ShouldBe(120m);
        lines.Single(x => x.Kind == LineKind.Id).OilOpening.ShouldBe(0m);
    }

    [Fact]
    public void Production_with_no_id_is_its_own_line_after_the_ids()
    {
        var lines = RegulatoryRules.Lines(
            0,
            new[] { Day(1, 0, 0, Oil(Truck, 100)) },
            new[] { Well(1, null, A, 40, 0, 0.4m), Well(1, "222", B, 35, 0, 0.35m), Well(1, "111", C, 25, 0, 0.25m) });

        lines.Select(x => (x.Kind, x.RegulatoryId, x.OilProduction)).ShouldBe(new[] { (LineKind.Id, "111", 25m), (LineKind.Id, "222", 35m), (LineKind.NoId, (string?)null, 40m) });
        Balances(lines);
    }

    [Fact]
    public void No_code_is_kept_apart_from_coded_volumes_by_source()
    {
        var lines = RegulatoryRules.Lines(
            0,
            new[] { Day(1, 0, 0, Oil(Truck, 70), Oil(null, 20), Oil(null, 10, DispositionSource.DirectEntry), Gas(null, 5), Gas(Fuel, 15)) },
            new[] { Well(1, "111", A, 100, 20, 1, 1) });

        var line = lines.Single();
        (line.OilDispositions, line.OilNoCode, line.GasDispositions, line.GasNoCode).ShouldBe((70m, 30m, 15m, 5m));
        line.Dispositions.Single(x => x.IsOil && x.CodeId == null).ShouldBe(new DispositionTotal(true, null, 0, 20, 10));
        Balances(lines);
    }

    [Fact]
    public void Hidden_completions_are_worked_out_apart_so_what_is_left_is_right()
    {
        // Two completions share an ID; one is hidden from the caller. The visible half keeps its own figures.
        var lines = RegulatoryRules.Lines(
            100,
            new[] { Day(1, 100, 100, Oil(Truck, 80)) },
            new[] { Well(1, "111", A, 60, 0, 0.75m), Well(1, "111", B, 20, 0, 0.25m, hidden: true) });

        lines.Select(x => (x.Kind, x.OilOpening, x.OilProduction, x.OilDispositions)).ShouldBe(new[] { (LineKind.Id, 75m, 60m, 60m), (LineKind.Hidden, 25m, 20m, 20m) });
        lines[0].CompletionIds.ShouldBe(new[] { A });
    }

    [Fact]
    public void An_empty_line_and_a_rounding_residue_are_left_out()
    {
        // Allocated to two decimals: 33.33 + 66.67 of 100, shares that do not quite add to one.
        var lines = RegulatoryRules.Lines(
            0,
            new[] { Day(1, 0, 0, Oil(Truck, 100)) },
            new[] { Well(1, "111", A, 33.33m, 0, 0.3333m), Well(1, "222", B, 66.67m, 0, 0.6666m), Well(1, "333", C, 0, 0, 0) });

        lines.Select(x => x.RegulatoryId).ShouldBe(new[] { "111", "222" });
    }

    [Fact]
    public void Whole_rounds_halves_away_from_zero()
    {
        new[] { 2.5m, -2.5m, 2.49m, 0.5m, -0.4m }.Select(RegulatoryRules.Whole).ShouldBe(new[] { 3m, -3m, 2m, 1m, 0m });
    }
}
