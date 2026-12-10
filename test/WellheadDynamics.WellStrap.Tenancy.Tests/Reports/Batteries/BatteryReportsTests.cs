using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Reports;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports.Batteries;

public class BatteryReportsTests : ReportTestBase
{
    private static readonly DateOnly D1 = new(2025, 3, 1);
    private static DateOnly Day(int n) => D1.AddDays(n - 1);

    private static Action<RunReportDto> Days(int from, int to, Action<RunReportDto>? more = null) => x =>
    {
        x.From = Day(from);
        x.To = Day(to);
        more?.Invoke(x);
    };

    private async Task<Dictionary<DateOnly, BatteryDailyProduction>> ProducedAsync(Guid batteryId) =>
        (await StoredAsync<BatteryDailyProduction>(x => x.BatteryId == batteryId)).ToDictionary(x => x.Date);

    private static int At(ReportResultDto result, string key) => result.Info.Columns.FindIndex(x => x.Key == key);

    [Fact]
    public async Task Daily_production_is_the_stored_figure_of_each_battery_day_with_comments_and_estimates_marked()
    {
        var tenant = await NewTenantAsync("rb-daily");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await SeedGaugingAsync(b, D1);
            var stored = await ProducedAsync(b.BatteryId);

            var result = await RunAsync("daily-production", Days(1, 4));

            result.Groups.Select(x => x.Heading).ShouldBe(new[] { "Arroyo Central", "Bluff North" });
            Lines(result).Where(x => x.StartsWith("Bluff North")).ShouldBe(new[]
            {
                "Bluff North | 2025-03-01 | 10 | 5 | 20 | ", "Bluff North | 2025-03-02 | 10 | 5 | 20 | Hauled water.",
                "Bluff North | 2025-03-03 | 10 | 5 | 20 | ", "Bluff North | 2025-03-04 | 10 | 5 | 20 | "
            });

            // The first battery's figures are exactly what gauging stored: a report never works them out again.
            var first = result.Groups[0];
            first.Rows.Select(x => x.Cells[At(result, "date")]).ShouldBe(stored.Keys.OrderBy(x => x).Cast<object?>());
            foreach (var row in first.Rows)
            {
                var day = stored[(DateOnly)row.Cells[At(result, "date")]!];
                row.Cells[At(result, "oil")].ShouldBe(day.Oil);
                row.Cells[At(result, "water")].ShouldBe(day.Water);
                row.Cells[At(result, "gas")].ShouldBe(day.Gas);
                row.Note.ShouldBe(day.IsOilEstimated || day.IsWaterEstimated || day.IsGasEstimated ? "est." : null);
            }

            // Twelve inches of oil at 1.67 barrels an inch came in on day 2; day 3 was not gauged and is an estimate.
            first.Rows.Single(x => (DateOnly)x.Cells[0]! == Day(2)).Cells[At(result, "oil")].ShouldBe(20.04m);
            first.Rows.Single(x => (DateOnly)x.Cells[0]! == Day(3)).Note.ShouldBe("est.");
            first.Rows.Single(x => (DateOnly)x.Cells[0]! == Day(2)).Cells[At(result, "comments")].ShouldBe("Gate was locked until noon.");

            first.Subtotals![At(result, "oil")].ShouldBe(stored.Values.Sum(x => x.Oil));
            result.Totals![At(result, "oil")].ShouldBe(stored.Values.Sum(x => x.Oil) + 40);
            result.Totals[At(result, "gas")].ShouldBe(stored.Values.Sum(x => x.Gas) + 80);

            // Both ends of the range count; one battery can be asked for alone.
            (await RunAsync("daily-production", Days(2, 3, x => x.BatteryId = b.Battery2Id))).RowCount.ShouldBe(2);
            (await RunAsync("daily-production", Days(5, 9))).RowCount.ShouldBe(0);
        });
    }

    [Fact]
    public async Task Production_summary_totals_and_averages_each_battery_and_keeps_to_what_the_user_sees()
    {
        var tenant = await NewTenantAsync("rb-summary");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await SeedGaugingAsync(b, D1);
            var batteries = GetRequiredService<IBatteriesAppService>();
            await batteries.CreateAsync(new SaveBatteryDto { OperatorId = b.OperatorId, Name = "Cedar Idle" });
            var retired = await batteries.CreateAsync(new SaveBatteryDto { OperatorId = b.OperatorId, Name = "Dry Gulch" });
            var repo = GetRequiredService<IRepository<Battery, Guid>>();
            var gone = await repo.GetAsync(retired.Id);
            gone.IsActive = false;
            await repo.UpdateAsync(gone, autoSave: true);
            var stored = (await ProducedAsync(b.BatteryId)).Values.ToList();

            var result = await RunAsync("production-summary", Days(1, 4));

            // An active battery with nothing gauged is listed, so it is seen to be idle; one out of use is not.
            Column(result, "battery").ShouldBe(new object?[] { "Arroyo Central", "Bluff North", "Cedar Idle" });
            Lines(result)[1].ShouldBe("Bluff North | 4 | 40 | 20 | 80 | 10 | 5 | 20");
            Lines(result)[2].ShouldBe("Cedar Idle | 0 | 0 | 0 | 0 |  |  | ");
            var first = result.Groups.Single().Rows[0].Cells;
            first[At(result, "days")].ShouldBe(stored.Count);
            first[At(result, "oil")].ShouldBe(stored.Sum(x => x.Oil));
            first[At(result, "oilPerDay")].ShouldBe(Math.Round(stored.Sum(x => x.Oil) / stored.Count, 2));
            result.Totals![At(result, "oil")].ShouldBe(stored.Sum(x => x.Oil) + 40);
            result.Totals[At(result, "oilPerDay")].ShouldBeNull();

            // Someone limited to the second battery gets its total alone.
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Battery, b.Battery2Id));
            await AsUserAsync(user, async () =>
            {
                var mine = await RunAsync("production-summary", Days(1, 4));
                Column(mine, "battery").ShouldBe(new object?[] { "Bluff North" });
                mine.Totals![At(mine, "oil")].ShouldBe(40m);
                mine.Totals[At(mine, "gas")].ShouldBe(80m);
            });
        });
    }

    [Fact]
    public async Task Production_against_average_sets_a_day_beside_the_days_before_it()
    {
        var tenant = await NewTenantAsync("rb-average");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            for (var day = 1; day <= 3; day++)
            {
                await DirectOnAsync(b.Battery2Id, Day(day), 10, 5, 20);
            }

            await DirectOnAsync(b.Battery2Id, Day(4), 12, 4, 20);

            var result = await RunAsync("production-against-average", x => x.To = Day(4));
            Lines(result).ShouldBe(new[] { "Bluff North | 12 | 10 | 2 | 20 | 4 | 5 | -1 | 20 | 20 | 0" });
            result.FiltersText.ShouldBe("Mar 4, 2025 · Against the 7 days before");

            // With nothing before the day there is no average to set it against.
            Lines(await RunAsync("production-against-average", x => x.To = Day(1))).ShouldBe(new[] { "Bluff North | 10 |  |  |  | 5 |  |  | 20 |  | " });
            // A day with no production of its own still shows what the average was.
            Lines(await RunAsync("production-against-average", x => x.To = Day(5))).ShouldBe(new[] { "Bluff North |  | 10.5 |  |  |  | 4.75 |  |  | 20 | " });
            // Thirty days back reaches no further than there is production.
            (await RunAsync("production-against-average", x => { x.To = Day(4); x.Option = "30"; })).FiltersText.ShouldEndWith("Against the 30 days before");
        });
    }

    [Fact]
    public async Task Tank_gauges_and_stock_on_hand_show_what_was_measured_and_what_each_tank_holds()
    {
        var tenant = await NewTenantAsync("rb-tanks");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var g = await SeedGaugingAsync(b, D1);
            var volumes = (await StoredAsync<TankDailyVolume>(x => x.TankId == g.TankId)).ToDictionary(x => x.Date);

            var gauges = await RunAsync("tank-gauges", Days(1, 4));
            Lines(gauges).ShouldBe(new[]
            {
                $"Arroyo Central | 2025-03-01 | Tank 1 | Oil | 5 | 0 | {Text(volumes[Day(1)].Volume)} | 0 | ",
                $"Arroyo Central | 2025-03-02 | Tank 1 | Oil | 6 | 0 | {Text(volumes[Day(2)].Volume)} | 0 | Gate was locked until noon.",
                $"Arroyo Central | 2025-03-04 | Tank 1 | Oil | 8 | 0 | {Text(volumes[Day(4)].Volume)} | 0 | "
            });
            volumes[Day(2)].Volume.ShouldBe(120.24m);

            // On the day nobody gauged, the tank holds the estimate, and the report says it is one.
            var stock = await RunAsync("stock-on-hand", x => x.To = Day(3));
            Lines(stock).ShouldBe(new[] { $"Arroyo Central | Tank 1 | Oil | 500 | {Text(volumes[Day(3)].Volume)} | {Text(Math.Round(volumes[Day(3)].Volume / 500 * 100, 1))} | 2025-03-03" });
            stock.Groups.Single().Rows.Single().Note.ShouldBe("est.");
            stock.Totals![At(stock, "barrels")].ShouldBe(volumes[Day(3)].Volume);

            // Days after the last gauge: the tank holds what it last held, as of that day.
            Column(await RunAsync("stock-on-hand", x => x.To = Day(9)), "asOf").ShouldBe(new object?[] { Day(4) });
            // Before the first gauge there is nothing known.
            (await RunAsync("stock-on-hand", x => x.To = Day(0))).RowCount.ShouldBe(0);

            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Battery, b.Battery2Id));
            await AsUserAsync(user, async () => (await RunAsync("stock-on-hand", x => x.To = Day(3))).RowCount.ShouldBe(0));
        });
    }

    [Fact]
    public async Task Run_tickets_list_each_ticket_with_where_the_oil_went()
    {
        var tenant = await NewTenantAsync("rb-tickets");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var g = await SeedGaugingAsync(b, D1);
            var lists = GetRequiredService<IListsAppService>();
            var sold = (await lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.RunTicketDisposition, Name = "Sold" })).Id;
            var hauler = (await lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.PurchaserTransporter, Name = "Plains Crude" })).Id;
            await TicketOnAsync(g.TankId, Day(4), new TicketValues("T-1002", Barrels: 150.5m, DispositionId: sold, PurchaserTransporterId: hauler, BsAndW: 0.3m, Gravity: 38.5m, Temperature: 71, Comments: "Seal 4471."));
            await TicketOnAsync(g.TankId, Day(2), new TicketValues("T-1001", Barrels: 20));

            var result = await RunAsync("run-tickets", Days(1, 4));
            Lines(result).ShouldBe(new[]
            {
                "Arroyo Central | 2025-03-02 | T-1001 | Tank 1 |  |  | 20 |  |  |  | ",
                "Arroyo Central | 2025-03-04 | T-1002 | Tank 1 | Sold | Plains Crude | 150.5 | 38.5 | 0.3 | 71 | Seal 4471."
            });
            result.Totals![At(result, "barrels")].ShouldBe(170.5m);
            (await RunAsync("run-tickets", Days(3, 3))).RowCount.ShouldBe(0);
        });
    }

    [Fact]
    public async Task Meter_volumes_by_day_and_by_month_come_from_the_readings_and_stored_volumes()
    {
        var tenant = await NewTenantAsync("rb-meters");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var g = await SeedGaugingAsync(b, D1);
            await ReadOnAsync(g.MeterId, new DateOnly(2025, 4, 1), 1400, adjustment: 5);
            var volumes = (await StoredAsync<MeterDailyVolume>(x => x.MeterId == g.MeterId)).ToDictionary(x => x.Date);

            var daily = await RunAsync("meter-volumes-daily", Days(1, 4));
            Lines(daily).Skip(1).ShouldBe(new[]
            {
                "Arroyo Central | 2025-03-02 | Gas sales | Gas | 1100 | 0 | 100", "Arroyo Central | 2025-03-03 | Gas sales | Gas | 1250 | 0 | 150",
                "Arroyo Central | 2025-03-04 | Gas sales | Gas | 1300 | 0 | 50"
            });
            daily.Totals![At(daily, "volume")].ShouldBe(volumes.Where(x => x.Key <= Day(4)).Sum(x => x.Value.Volume));

            var monthly = await RunAsync("meter-volumes-monthly", x => { x.From = D1; x.To = new DateOnly(2025, 4, 15); });
            var march = volumes.Where(x => x.Key.Month == 3).Select(x => x.Value).ToList();
            var april = volumes.Where(x => x.Key.Month == 4).Select(x => x.Value).ToList();
            Lines(monthly).ShouldBe(new[]
            {
                $"Arroyo Central | 2025-03-01 | Gas sales | Gas | 1000 | 1300 | {Text(march.Sum(x => x.Volume))} | {march.Count} | {Text(Math.Round(march.Sum(x => x.Volume) / march.Count, 2))}",
                $"Arroyo Central | 2025-04-01 | Gas sales | Gas | 1400 | 1400 | {Text(april.Sum(x => x.Volume))} | {april.Count} | {Text(Math.Round(april.Sum(x => x.Volume) / april.Count, 2))}"
            });
            monthly.FiltersText.ShouldBe("Mar 2025 to Apr 2025");
        });
    }

    [Fact]
    public async Task Missing_gauges_lists_the_days_a_tank_or_meter_in_use_has_no_entry()
    {
        var tenant = await NewTenantAsync("rb-missing");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await SeedGaugingAsync(b, D1);
            // A tank that has never been gauged is not yet in use, and is not chased.
            await AddTankAsync(b.BatteryId, "Tank 2");

            Lines(await RunAsync("missing-gauges", Days(1, 4))).ShouldBe(new[] { "Arroyo Central | 2025-03-03 | Tank 1 | No gauge" });
            // Before its first entry a tank is not missing anything; after its last it is.
            Lines(await RunAsync("missing-gauges", Days(-3, 6))).ShouldBe(new[]
            {
                "Arroyo Central | 2025-03-03 | Tank 1 | No gauge", "Arroyo Central | 2025-03-05 | Tank 1 | No gauge", "Arroyo Central | 2025-03-05 | Gas sales | No reading",
                "Arroyo Central | 2025-03-06 | Tank 1 | No gauge", "Arroyo Central | 2025-03-06 | Gas sales | No reading"
            });
        });
    }

    [Fact]
    public async Task Battery_setup_lists_each_battery_with_its_tanks_meters_and_the_wells_that_flow_to_it()
    {
        var tenant = await NewTenantAsync("rb-setup");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await SeedGaugingAsync(b, D1);
            await AddWellAsync(b, "1");
            await AddWellAsync(b, "2");
            var (_, moved) = await AddWellAsync(b, "3");
            await ChangeOnAsync(moved, new DateOnly(2025, 1, 5), On(b, b.Active, place: 2));
            var repo = GetRequiredService<IRepository<Battery, Guid>>();
            var battery = await repo.GetAsync(b.BatteryId);
            battery.RouteId = b.RouteId;
            battery.ClosedThrough = new DateOnly(2025, 2, 28);
            await repo.UpdateAsync(battery, autoSave: true);

            var result = await RunAsync("battery-setup");
            Lines(result).ShouldBe(new[]
            {
                "Arroyo Central | Battery | Arroyo Central |  |  | Route A · closed through Feb 28, 2025",
                "Arroyo Central | Tank | Tank 1 | Oil | 500 | 1.67 bbl per inch",
                "Arroyo Central | Meter | Gas sales | Gas |  | Counted",
                "Arroyo Central | Well | Arroyo State # 1 | Oil |  | Active",
                "Arroyo Central | Well | Arroyo State # 2 | Oil |  | Active",
                "Bluff North | Battery | Bluff North |  |  | ",
                "Bluff North | Well | Arroyo State # 3 | Oil |  | Active"
            });
        });
    }
}
