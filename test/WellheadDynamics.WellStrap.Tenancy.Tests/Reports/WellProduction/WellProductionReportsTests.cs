using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports.WellProduction;

public class WellProductionReportsTests : ReportTestBase
{
    private static readonly DateOnly D1 = new(2025, 3, 1);
    private static readonly DateOnly Tested = new(2025, 2, 20);
    private static DateOnly Day(int n) => D1.AddDays(n - 1);

    private static Action<RunReportDto> Days(int from, int to, Action<RunReportDto>? more = null) => x =>
    {
        x.From = Day(from);
        x.To = Day(to);
        more?.Invoke(x);
    };

    private static int At(ReportResultDto result, string key) => result.Info.Columns.FindIndex(x => x.Key == key);

    private record Field(Basics B, Completion A1, Completion A2, Completion B1);

    private Task TestOnAsync(Completion completion, DateOnly date, decimal oil, decimal water = 0, decimal gas = 0, bool use = true, string? comments = null) =>
        Tests.SetAsync(completion, date, new WellTestValues(Oil: oil, Water: water, Gas: gas, UseForAllocation: use, TubingPressure: 40, Comments: comments), true);

    /// <summary>
    /// Two wells on the first battery (tested 6 and 4 barrels a day) and one on the second (5). Both
    /// batteries make the same every day for four days. On day 3 the second well moves to the second
    /// battery and its route, so from then on it shares there.
    /// </summary>
    private async Task<Field> SeedFieldAsync()
    {
        var b = await SeedBasicsAsync();
        var (_, a1) = await AddWellAsync(b, "1");
        var (_, a2) = await AddWellAsync(b, "2");
        var (_, b1) = await AddWellAsync(b, "1", On(b, b.Active, place: 2), leaseId: b.Lease2Id);
        await TestOnAsync(a1, Tested, 6, 2, 30, comments: "24 hour test.");
        await TestOnAsync(a2, Tested, 4, 0, 10);
        await TestOnAsync(b1, Tested, 5, 5, 20);
        await ChangeOnAsync(a2, Day(3), On(b, b.Active, place: 2));
        for (var day = 1; day <= 4; day++)
        {
            await DirectOnAsync(b.BatteryId, Day(day), 20, 4, 80);
            await DirectOnAsync(b.Battery2Id, Day(day), 9, 5, 30);
        }

        await Allocations.RebuildAsync(b.BatteryId);
        await Allocations.RebuildAsync(b.Battery2Id);
        return new Field(b, a1, a2, b1);
    }

    [Fact]
    public async Task Daily_well_production_is_each_wells_stored_share_and_adds_up_to_its_battery()
    {
        var tenant = await NewTenantAsync("rwp-daily");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedFieldAsync();
            var stored = await StoredAsync<WellDailyAllocation>(x => x.Date >= Day(1) && x.Date <= Day(4));

            var result = await RunAsync("daily-well-production", Days(1, 4));

            result.Info.GroupLabel.ShouldBe("Lease");
            result.RowCount.ShouldBe(stored.Count);
            // Six parts in ten of the first battery's 20 barrels on day 1; all of it once the other well had moved.
            Lines(result).Where(x => x.StartsWith("Arroyo State | 2025-03-01")).ShouldBe(new[] { "Arroyo State | 2025-03-01 | 1 | 12 | 4 | 60", "Arroyo State | 2025-03-01 | 2 | 8 | 0 | 20" });
            Lines(result).ShouldContain("Arroyo State | 2025-03-03 | 1 | 20 | 4 | 80");
            result.Totals![At(result, "oil")].ShouldBe(stored.Sum(x => x.Oil ?? 0));
            result.Totals[At(result, "oil")].ShouldBe(4 * 20m + 4 * 9m);

            // By battery: the well that moved is under the first battery for two days and the second for two.
            var byBattery = await RunAsync("daily-well-production", Days(1, 4, x => x.Option = "battery"));
            byBattery.Info.GroupLabel.ShouldBe("Battery");
            var moved = Lines(byBattery).Where(x => x.Contains("| Arroyo State # 2 |")).ToList();
            moved.Select(x => x.Split(" | ")[0] + " " + x.Split(" | ")[1]).ShouldBe(new[]
            {
                "Arroyo Central 2025-03-01", "Arroyo Central 2025-03-02", "Bluff North 2025-03-03", "Bluff North 2025-03-04"
            });
            // Each battery's wells add up to what the battery made each day.
            foreach (var group in byBattery.Groups)
            {
                group.Subtotals![At(byBattery, "oil")].ShouldBe(group.Heading == "Arroyo Central" ? 80m : 36m);
            }

            // By route as it was each day: the route the well left shows it only for the days it was there.
            var routeA = await RunAsync("daily-well-production", Days(1, 4, x => x.RouteId = f.B.RouteId));
            Lines(routeA).Count(x => x.Contains(" | 2 | ")).ShouldBe(2);
            routeA.Totals![At(routeA, "oil")].ShouldBe(80m);
            var routeB = await RunAsync("daily-well-production", Days(1, 4, x => x.RouteId = f.B.Route2Id));
            routeB.Totals![At(routeB, "oil")].ShouldBe(36m);
        });
    }

    [Fact]
    public async Task Well_allocations_show_the_test_and_share_behind_each_day_and_the_months_totals()
    {
        var tenant = await NewTenantAsync("rwp-alloc");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedFieldAsync();
            var one = (await StoredAsync<WellDailyAllocation>(x => x.CompletionId == f.A1.Id)).ToDictionary(x => x.Date);

            var daily = await RunAsync("well-allocations-daily", Days(1, 4));
            daily.Info.GroupLabel.ShouldBe("Battery");
            Lines(daily)[0].ShouldBe("Arroyo Central | 2025-03-01 | Arroyo State # 1 | 12 | 4 | 60 | 2025-02-20 | 9 | 60 | 100 | 75 | Yes | 0");
            var first = daily.Groups[0].Rows.Where(x => (string)x.Cells[At(daily, "well")]! == "Arroyo State # 1").ToList();
            first.Select(x => x.Cells[At(daily, "oil")]).ShouldBe(one.Values.OrderBy(x => x.Date).Select(x => (object?)x.Oil));
            first.Last().Cells[At(daily, "oilShare")].ShouldBe(100m);

            var monthly = await RunAsync("well-allocations-monthly", x => { x.From = D1; x.To = D1; });
            monthly.Info.GroupLabel.ShouldBe("Lease");
            var two = await StoredAsync<WellDailyAllocation>(x => x.CompletionId == f.A2.Id);
            var three = await StoredAsync<WellDailyAllocation>(x => x.CompletionId == f.B1.Id);
            Lines(monthly).ShouldBe(new[]
            {
                "Arroyo State | 2025-03-01 | 1 | 64 | 16 | 280 | 4 | 31",
                $"Arroyo State | 2025-03-01 | 2 | {Text(two.Sum(x => x.Oil ?? 0))} | {Text(two.Sum(x => x.Water ?? 0))} | {Text(two.Sum(x => x.Gas ?? 0))} | 4 | 31",
                $"Bluff Unit | 2025-03-01 | 1 | {Text(three.Sum(x => x.Oil ?? 0))} | {Text(three.Sum(x => x.Water ?? 0))} | {Text(three.Sum(x => x.Gas ?? 0))} | 4 | 31"
            });
            // Sixteen barrels from the first battery on its first two days, and its share of the second's nine after.
            two.Where(x => x.Date <= Day(2)).Sum(x => x.Oil).ShouldBe(16m);
            monthly.Totals![At(monthly, "oil")].ShouldBe(116m);
        });
    }

    [Fact]
    public async Task Well_tests_are_listed_in_a_range_or_as_each_wells_most_recent_and_by_month_end()
    {
        var tenant = await NewTenantAsync("rwp-tests");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedFieldAsync();
            await TestOnAsync(f.A1, Day(2), 7, 2, 31);
            // A test not used for allocation is a test all the same, but is never "the test in use".
            await TestOnAsync(f.A1, Day(20), 99, use: false);

            var range = await RunAsync("well-test-detail", x => { x.From = Tested; x.To = Day(2); });
            Lines(range).ShouldBe(new[]
            {
                "Arroyo State | 1 | 2025-02-20 |  | 6 | 2 | 30 | Yes | 40 |  | 24 hour test.", "Arroyo State | 1 | 2025-03-02 |  | 7 | 2 | 31 | Yes | 40 |  | ",
                "Arroyo State | 2 | 2025-02-20 |  | 4 | 0 | 10 | Yes | 40 |  | ", "Bluff Unit | 1 | 2025-02-20 |  | 5 | 5 | 20 | Yes | 40 |  | "
            });

            var latest = await RunAsync("well-test-detail", x => x.Option = "latest");
            latest.Dates.ShouldBe(ReportDates.None);
            Column(latest, "date").ShouldBe(new object?[] { Day(20), Tested, Tested });
            Column(latest, "used").First().ShouldBe("No");

            var monthEnd = await RunAsync("last-test-of-month", x => { x.From = new DateOnly(2025, 1, 1); x.To = D1; });
            Lines(monthEnd).ShouldBe(new[]
            {
                // Nothing in January: nobody had been tested yet.
                "2025-02-01 | Arroyo State | 1 | 2025-02-20 | 6 | 2 | 30", "2025-02-01 | Arroyo State | 2 | 2025-02-20 | 4 | 0 | 10", "2025-02-01 | Bluff Unit | 1 | 2025-02-20 | 5 | 5 | 20",
                "2025-03-01 | Arroyo State | 1 | 2025-03-02 | 7 | 2 | 31", "2025-03-01 | Arroyo State | 2 | 2025-02-20 | 4 | 0 | 10", "2025-03-01 | Bluff Unit | 1 | 2025-02-20 | 5 | 5 | 20"
            });

            // Tests need the gauging permission; allocations need production.
            using (Permissions.Deny(WellStrapPermissions.Production.Default))
            {
                (await Reports.GetListAsync()).Select(x => x.Key).ShouldContain("well-test-detail");
                (await Reports.GetListAsync()).Select(x => x.Key).ShouldNotContain("daily-well-production");
            }
        });
    }

    [Fact]
    public async Task Fluid_levels_are_listed_with_the_test_the_well_was_on_at_the_time()
    {
        var tenant = await NewTenantAsync("rwp-levels");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedFieldAsync();
            await TestOnAsync(f.A1, Day(3), 7, 2, 31);
            async Task LevelAsync(Completion c, DateOnly date, decimal depth, FluidLevelKind kind = FluidLevelKind.Producing, string? comments = null) =>
                await Detail.AddFluidLevelAsync(c.WellId, new SaveFluidLevelDto { CompletionId = c.Id, Date = date, Depth = depth, Kind = kind, IsStable = kind == FluidLevelKind.Producing, Comments = comments });
            await LevelAsync(f.A1, Day(2), 4180);
            await LevelAsync(f.A1, Day(4), 4010, FluidLevelKind.Static, "Shut in 48 hours.");
            await LevelAsync(f.B1, new DateOnly(2025, 1, 10), 3000);

            Lines(await RunAsync("fluid-levels", Days(1, 4))).ShouldBe(new[]
            {
                "Arroyo State | 1 | 2025-03-02 | Producing | 4180 | Yes |  | 2025-02-20 | 6 | 2 | 30",
                "Arroyo State | 1 | 2025-03-04 | Static | 4010 | No | Shut in 48 hours. | 2025-03-03 | 7 | 2 | 31"
            });

            // Each well's latest: the one shot before anyone tested the well has no test beside it.
            Lines(await RunAsync("fluid-levels", x => x.Option = "latest")).ShouldBe(new[]
            {
                "Arroyo State | 1 | 2025-03-04 | Static | 4010 | No | Shut in 48 hours. | 2025-03-03 | 7 | 2 | 31", "Bluff Unit | 1 | 2025-01-10 | Producing | 3000 | Yes |  |  |  |  | "
            });

            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, f.B.Route2Id));
            // The first well is not on that route; the well that moved there has no fluid level.
            await AsUserAsync(user, async () =>
                (await RunAsync("fluid-levels", x => x.Option = "latest")).Groups.Select(x => x.Heading).ShouldBe(new[] { "Bluff Unit" }));
        });
    }
}
