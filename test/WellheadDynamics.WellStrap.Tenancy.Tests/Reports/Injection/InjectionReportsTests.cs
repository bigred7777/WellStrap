using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports.Injection;

public class InjectionReportsTests : ReportTestBase
{
    private static readonly DateOnly D1 = new(2025, 3, 1);
    private static DateOnly Day(int n) => D1.AddDays(n - 1);

    private static int At(ReportResultDto result, string key) => result.Info.Columns.FindIndex(x => x.Key == key);

    private async Task ReadAsync(Completion completion, int day, decimal reading, InjectionProduct product = InjectionProduct.Water, decimal adjustment = 0, int? tubing = null, string? comments = null)
    {
        await GetRequiredService<InjectionManager>().SetAsync(completion, product, Day(day), new InjectionValues(reading, adjustment, tubing, Comments: comments), true);
        await GetRequiredService<InjectionCalculator>().ChangedAsync(completion.Id, product, Day(day));
    }

    /// <summary>
    /// A water injector on the first lease, read on days 1, 2, 4 and 5 (day 3 is estimated), which moves to
    /// the second battery and route on day 4; and a gas injector on the second lease read on days 1 and 2.
    /// </summary>
    private async Task<Basics> SeedInjectionAsync()
    {
        var b = await SeedBasicsAsync();
        var (_, water) = await AddWellAsync(b, "5", On(b, b.Active) with { ClassId = b.Injection, LiftTypeId = null });
        var (_, gas) = await AddWellAsync(b, "6", On(b, b.Active, place: 2) with { ClassId = b.Injection, LiftTypeId = null }, leaseId: b.Lease2Id);
        await ReadAsync(water, 1, 1000, tubing: 900);
        await ReadAsync(water, 2, 1100, tubing: 950);
        await ReadAsync(water, 4, 1300, tubing: 1000, comments: "Meter sticking.");
        await ReadAsync(water, 5, 1320, adjustment: 30);
        await ReadAsync(gas, 1, 500, InjectionProduct.Gas);
        await ReadAsync(gas, 2, 560, InjectionProduct.Gas);
        await ChangeOnAsync(water, Day(4), On(b, b.Active, place: 2) with { ClassId = b.Injection, LiftTypeId = null });
        return b;
    }

    [Fact]
    public async Task Injection_daily_shows_each_days_stored_volume_beside_the_reading_behind_it()
    {
        var tenant = await NewTenantAsync("rin-daily");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedInjectionAsync();
            var stored = await StoredAsync<InjectionDailyVolume>(x => x.Date >= Day(1) && x.Date <= Day(5));

            var result = await RunAsync("injection-daily", x => { x.From = Day(1); x.To = Day(5); });

            result.Info.GroupLabel.ShouldBe("Lease");
            result.RowCount.ShouldBe(stored.Count);
            Lines(result).ShouldContain("Arroyo State | 2025-03-02 | 5 | Water | 1100 | 0 | 100 | 950 |  | ");
            // A day between readings: its share of the gap, marked, with no reading of its own.
            Lines(result).ShouldContain("Arroyo State | 2025-03-03 | 5 | Water |  |  | 100 |  |  | ");
            Lines(result).ShouldContain("Arroyo State | 2025-03-04 | 5 | Water | 1300 | 0 | 100 | 1000 |  | Meter sticking.");
            Lines(result).ShouldContain("Arroyo State | 2025-03-05 | 5 | Water | 1320 | 30 | 50 |  |  | ");
            Lines(result).ShouldContain("Bluff Unit | 2025-03-02 | 6 | Gas | 560 | 0 | 60 |  |  | ");
            result.Groups[0].Rows.Where(x => x.Note != null).Select(x => x.Cells[At(result, "date")]).ShouldBe(new object?[] { Day(3), Day(4) });
            result.Groups[0].Rows.Sum(x => (decimal)x.Cells[At(result, "volume")]!).ShouldBe(stored.Where(x => x.Product == InjectionProduct.Water).Sum(x => x.Volume));
            // Barrels and MCF are not added together.
            result.Totals.ShouldBeNull();

            // By route as it was each day: the injector left route A on day 4.
            var routeA = await RunAsync("injection-daily", x => { x.From = Day(1); x.To = Day(5); x.RouteId = b.RouteId; });
            Column(routeA, "date").Cast<DateOnly>().Max().ShouldBe(Day(3));
            routeA.Groups.Select(x => x.Heading).ShouldBe(new[] { "Arroyo State" });

            using (Permissions.Deny(WellStrapPermissions.Gauging.Default))
            {
                (await Reports.GetListAsync()).Select(x => x.Key).ShouldNotContain("injection-daily");
            }
        });
    }

    [Fact]
    public async Task Injection_monthly_adds_the_month_up_by_lease_or_by_the_battery_the_well_was_on()
    {
        var tenant = await NewTenantAsync("rin-monthly");
        await InTenantAsync(tenant, async () =>
        {
            await SeedInjectionAsync();

            var byLease = await RunAsync("injection-monthly", x => { x.From = Day(9); x.To = Day(9); });
            byLease.Info.GroupLabel.ShouldBe("Lease");
            Lines(byLease).ShouldBe(new[] { "Arroyo State | 2025-03-01 | 5 | Water | 350 |  | 4 | 900 | 1000", "Bluff Unit | 2025-03-01 | 6 | Gas |  | 60 | 2 |  | " });
            byLease.Totals![At(byLease, "barrels")].ShouldBe(350m);
            byLease.Totals[At(byLease, "mcf")].ShouldBe(60m);

            // By battery, the injector that moved has a line under each for the days it was there.
            var byBattery = await RunAsync("injection-monthly", x => { x.From = D1; x.To = D1; x.Option = "battery"; });
            byBattery.Info.GroupLabel.ShouldBe("Battery");
            Lines(byBattery).ShouldBe(new[]
            {
                "Arroyo Central | 2025-03-01 | Arroyo State # 5 | Water | 200 |  | 2 | 900 | 950",
                "Bluff North | 2025-03-01 | Arroyo State # 5 | Water | 150 |  | 2 | 1000 | 1000", "Bluff North | 2025-03-01 | Bluff Unit # 6 | Gas |  | 60 | 2 |  | "
            });
            byBattery.Groups[1].Subtotals![At(byBattery, "barrels")].ShouldBe(150m);

            // A month with nothing injected has no lines.
            (await RunAsync("injection-monthly", x => { x.From = new DateOnly(2025, 1, 1); x.To = new DateOnly(2025, 2, 1); })).RowCount.ShouldBe(0);
        });
    }
}
