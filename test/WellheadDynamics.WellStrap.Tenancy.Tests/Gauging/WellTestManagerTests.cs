using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Gauging;

public class WellTestManagerTests : GaugingTestBase
{
    private IRepository<WellTest, Guid> Stored => GetRequiredService<IRepository<WellTest, Guid>>();

    private async Task<string> CodeAsync(Func<Task> call) => (await Should.ThrowAsync<BusinessException>(call)).Code!;

    private async Task RunAsync(string tenantName, Func<Basics, Completion, Task> test)
    {
        var tenant = await NewTenantAsync(tenantName);
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await test(b, (await AddWellAsync(b, "1")).completion);
        });
    }

    [Fact]
    public Task A_test_typed_as_rates_stores_them_and_no_volumes() => RunAsync("test-rates", async (_, completion) =>
    {
        var test = await Tests.SetAsync(completion, Day(3), new WellTestValues(
            Oil: 4.204m, Water: 12, Gas: 9, TubingPressure: 40, CasingPressure: 45, LinePressure: 30, Choke: " 24/64 ",
            StrokesPerMinute: 8.5m, StrokeLength: 74, Comments: " After the pump change "), false);

        var stored = (await Stored.GetListAsync()).Single();
        stored.Id.ShouldBe(test.Id);
        stored.CompletionId.ShouldBe(completion.Id);
        stored.Date.ShouldBe(Day(3));
        (stored.OilRate, stored.WaterRate, stored.GasRate).ShouldBe((4.2m, 12m, 9m));
        (stored.TestHours, stored.OilVolume, stored.WaterVolume, stored.GasVolume, stored.GasInjected)
            .ShouldBe(((decimal?)null, (decimal?)null, (decimal?)null, (decimal?)null, (decimal?)null));
        (stored.TubingPressure, stored.CasingPressure, stored.LinePressure).ShouldBe((40, 45, 30));
        stored.Choke.ShouldBe("24/64");
        (stored.StrokesPerMinute, stored.StrokeLength).ShouldBe((8.5m, 74m));
        stored.Comments.ShouldBe("After the pump change");
        stored.UseForAllocation.ShouldBeTrue();
    });

    [Fact]
    public Task A_test_with_hours_stores_volumes_and_works_out_rates() => RunAsync("test-volumes", async (_, completion) =>
    {
        await Tests.SetAsync(completion, Day(3), new WellTestValues(TestHours: 6, Oil: 4.5m, Water: 1.6m, Gas: 40, GasInjected: 25), false);

        var stored = (await Stored.GetListAsync()).Single();
        (stored.TestHours, stored.OilVolume, stored.WaterVolume, stored.GasVolume, stored.GasInjected).ShouldBe((6m, 4.5m, 1.6m, 40m, 25m));
        (stored.OilRate, stored.WaterRate, stored.GasRate).ShouldBe((18.00m, 6.40m, 60.00m));

        // Oil only: the others were not measured and have no rate.
        await Tests.SetAsync(completion, Day(2), new WellTestValues(TestHours: 12, Oil: 3), false);
        var oilOnly = (await Stored.GetListAsync()).Single(x => x.Date == Day(2));
        (oilOnly.OilRate, oilOnly.WaterRate, oilOnly.GasRate, oilOnly.WaterVolume).ShouldBe((6m, 0m, 0m, (decimal?)null));
    });

    [Fact]
    public Task Setting_a_test_twice_for_a_day_keeps_one_row_with_the_later_values() => RunAsync("test-twice", async (_, completion) =>
    {
        var first = await Tests.SetAsync(completion, Day(3), new WellTestValues(Oil: 4, Water: 12, Gas: 9), false);
        var second = await Tests.SetAsync(completion, Day(3), new WellTestValues(Oil: 5, CasingPressure: 50, UseForAllocation: false), false);
        await Tests.SetAsync(completion, Day(1), new WellTestValues(Oil: 6), false);

        second.Id.ShouldBe(first.Id);
        var rows = (await Stored.GetListAsync()).OrderBy(x => x.Date).ToList();
        rows.Count.ShouldBe(2);
        (rows[0].OilRate, rows[0].WaterRate, rows[0].GasRate, rows[0].CasingPressure, rows[0].UseForAllocation).ShouldBe((5m, 0m, 0m, 50, false));

        (await Tests.RemoveAsync(completion, Day(3), false)).ShouldBeTrue();
        (await Tests.RemoveAsync(completion, Day(3), false)).ShouldBeFalse();
        (await Stored.GetListAsync()).Single().Date.ShouldBe(Day(1));
    });

    [Fact]
    public Task Changing_a_test_between_volumes_and_rates_keeps_nothing_of_the_other() => RunAsync("test-switch", async (_, completion) =>
    {
        await Tests.SetAsync(completion, Day(3), new WellTestValues(TestHours: 6, Oil: 4.5m, Water: 1.6m, Gas: 40, GasInjected: 25), false);
        await Tests.SetAsync(completion, Day(3), new WellTestValues(Oil: 17, Gas: 55), false);
        var asRates = (await Stored.GetListAsync()).Single();
        (asRates.TestHours, asRates.OilVolume, asRates.WaterVolume, asRates.GasVolume, asRates.GasInjected)
            .ShouldBe(((decimal?)null, (decimal?)null, (decimal?)null, (decimal?)null, (decimal?)null));
        (asRates.OilRate, asRates.WaterRate, asRates.GasRate).ShouldBe((17m, 0m, 55m));

        await Tests.SetAsync(completion, Day(3), new WellTestValues(TestHours: 24, Oil: 16), false);
        var asVolumes = (await Stored.GetListAsync()).Single();
        (asVolumes.TestHours, asVolumes.OilVolume, asVolumes.GasVolume, asVolumes.OilRate, asVolumes.GasRate).ShouldBe((24m, 16m, null, 16m, 0m));
    });

    [Fact]
    public Task A_test_that_cannot_be_right_is_refused() => RunAsync("test-refusals", async (_, completion) =>
    {
        var cases = new (WellTestValues Values, int DaysAgo, string Code)[]
        {
            (new WellTestValues(Oil: 4), -1, "WellStrap:Gauging:FutureDate"),
            (new WellTestValues(CasingPressure: 40), 1, "WellStrap:WellTests:NothingEntered"),
            (new WellTestValues(TestHours: 6), 1, "WellStrap:WellTests:NothingEntered"),
            (new WellTestValues(TestHours: 0, Oil: 4), 1, "WellStrap:WellTests:InvalidHours"),
            (new WellTestValues(TestHours: -1, Oil: 4), 1, "WellStrap:WellTests:InvalidHours"),
            (new WellTestValues(TestHours: 744.5m, Oil: 4), 1, "WellStrap:WellTests:InvalidHours"),
            (new WellTestValues(Oil: -1), 1, "WellStrap:Gauging:NegativeValue"),
            (new WellTestValues(Oil: 1, Water: -0.01m), 1, "WellStrap:Gauging:NegativeValue"),
            (new WellTestValues(Oil: 1, CasingPressure: -5), 1, "WellStrap:Gauging:NegativeValue"),
            (new WellTestValues(TestHours: 6, Gas: 10, GasInjected: -1), 1, "WellStrap:Gauging:NegativeValue"),
            (new WellTestValues(Gas: 10, GasInjected: 5), 1, "WellStrap:WellTests:GasInjectedNeedsHours"),
            (new WellTestValues(Oil: 10_000_000_000m), 1, "WellStrap:Gauging:OutOfRange"),
            (new WellTestValues(Oil: 1, TubingPressure: 100_001), 1, "WellStrap:Gauging:OutOfRange"),
            (new WellTestValues(Oil: 1, StrokesPerMinute: 1000), 1, "WellStrap:Gauging:OutOfRange")
        };
        foreach (var (values, daysAgo, code) in cases)
        {
            (await CodeAsync(() => Tests.SetAsync(completion, Day(daysAgo), values, true))).ShouldBe(code, values.ToString());
        }

        (await Stored.GetCountAsync()).ShouldBe(0);

        // On the edges: today, a month of hours, zero rates, no gas injected.
        await Tests.SetAsync(completion, Today, new WellTestValues(TestHours: 744, Oil: 0), false);
        await Tests.SetAsync(completion, Day(1), new WellTestValues(Oil: 0, Water: 0, Gas: 0, GasInjected: 0), false);
    });

    [Fact]
    public Task A_closed_day_follows_the_battery_the_completion_flowed_to_on_that_date() => RunAsync("test-closed", async (b, completion) =>
    {
        // On the first battery until ten days ago, then on the second. Only the first is closed, through five days ago.
        await GetRequiredService<CompletionManager>().RecordChangeAsync(
            completion, Day(10), b.ActiveValues with { BatteryId = b.Battery2Id });
        await GetRequiredService<IRepository<Completion, Guid>>().UpdateAsync(completion, autoSave: true);
        await CloseAsync(b.BatteryId, 5);
        completion = await CompletionAsync(completion.Id);
        var oil = new WellTestValues(Oil: 4);

        (await CodeAsync(() => Tests.SetAsync(completion, Day(11), oil, false))).ShouldBe("WellStrap:Gauging:PeriodClosed");
        (await CodeAsync(() => Tests.RemoveAsync(completion, Day(11), false))).ShouldBe("WellStrap:Gauging:PeriodClosed");
        await Tests.SetAsync(completion, Day(11), oil, true);

        // From the change on, the second battery decides, and it is open: even on days the first has closed.
        await Tests.SetAsync(completion, Day(10), oil, false);
        await Tests.SetAsync(completion, Day(7), oil, false);
        await CloseAsync(b.Battery2Id, 7);
        (await CodeAsync(() => Tests.SetAsync(completion, Day(7), oil, false))).ShouldBe("WellStrap:Gauging:PeriodClosed");
        await Tests.SetAsync(completion, Day(6), oil, false);
        (await Stored.GetCountAsync()).ShouldBe(4);
    });

    [Fact]
    public async Task A_completion_with_no_battery_is_never_closed()
    {
        var tenant = await NewTenantAsync("test-nobattery");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await CloseAsync(b.BatteryId, 0);
            await CloseAsync(b.Battery2Id, 0);
            var completion = await AddInjectorAsync(b, "9");
            await Tests.SetAsync(completion, Day(30), new WellTestValues(Oil: 4), false);

            // And a day before the completion existed has no battery either.
            var producer = (await AddWellAsync(b, "1", effective: Day(20))).completion;
            await Tests.SetAsync(producer, Day(25), new WellTestValues(Oil: 4), false);
            (await CodeAsync(() => Tests.SetAsync(producer, Day(20), new WellTestValues(Oil: 4), false))).ShouldBe("WellStrap:Gauging:PeriodClosed");
        });
    }

    [Fact]
    public async Task Tests_of_one_tenant_are_not_visible_from_another()
    {
        var one = await NewTenantAsync("test-iso-one");
        var two = await NewTenantAsync("test-iso-two");
        await InTenantAsync(one, async () =>
        {
            var b = await SeedBasicsAsync();
            await Tests.SetAsync((await AddWellAsync(b, "1")).completion, Day(1), new WellTestValues(Oil: 4), false);
        });
        await InTenantAsync(two, async () => (await Stored.GetCountAsync()).ShouldBe(0));
        await InTenantAsync(one, async () => (await Stored.GetCountAsync()).ShouldBe(1));
    }
}
