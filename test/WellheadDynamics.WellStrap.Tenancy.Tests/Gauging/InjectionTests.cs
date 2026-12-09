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

/// <summary>Injection readings and the daily volumes stored from them. Every test ends by checking a rebuild would change nothing.</summary>
public class InjectionTests : GaugingTestBase
{
    private IRepository<InjectionReading, Guid> Readings => GetRequiredService<IRepository<InjectionReading, Guid>>();
    private IRepository<InjectionDailyVolume, Guid> Volumes => GetRequiredService<IRepository<InjectionDailyVolume, Guid>>();

    private async Task<string> CodeAsync(Func<Task> call) => (await Should.ThrowAsync<BusinessException>(call)).Code!;

    private async Task RunAsync(string tenantName, Func<Basics, Completion, Task> test)
    {
        var tenant = await NewTenantAsync(tenantName);
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var completion = await AddInjectorAsync(b, "14");
            await test(b, completion);
            (await InjectionCalculator.MatchesRebuildAsync(completion.Id)).ShouldBeTrue("a rebuild from the readings would change the stored volumes");
        });
    }

    [Fact]
    public Task Two_days_running_give_the_difference() => RunAsync("inj-two", async (_, c) =>
    {
        await Injection.SetAsync(c, InjectionProduct.Water, Day(2), new InjectionValues(412880, 0, 1180, 0, " Steady "), false);
        await InjectionCalculator.ChangedAsync(c.Id, InjectionProduct.Water, Day(2));
        await InjectAsync(c, 1, 413205);

        var reading = (await Readings.GetListAsync()).Single(x => x.Date == Day(2));
        (reading.CompletionId, reading.Product, reading.Reading, reading.TubingPressure, reading.CasingPressure, reading.Comments)
            .ShouldBe((c.Id, InjectionProduct.Water, 412880m, 1180, 0, "Steady"));
        var day = (await InjectedAsync(c, 1))!;
        (day.Volume, day.IsEstimated, day.DaysCovered).ShouldBe((325m, false, 1));

        // Setting the same day again changes the one reading.
        await InjectAsync(c, 1, 413200, adjustment: -5);
        (await Readings.GetCountAsync()).ShouldBe(2);
        (await InjectedAsync(c, 1))!.Volume.ShouldBe(315);
    });

    [Fact]
    public Task A_first_reading_gives_only_its_adjustment() => RunAsync("inj-first", async (_, c) =>
    {
        await InjectAsync(c, 3, 412880);
        (await InjectedAsync(c, 3))!.Volume.ShouldBe(0);
        await InjectAsync(c, 3, 412880, adjustment: 40);
        (await InjectedAsync(c, 3))!.Volume.ShouldBe(40);
    });

    [Fact]
    public Task A_gap_is_shared_and_marked_estimated_and_reading_a_missed_day_splits_it() => RunAsync("inj-gap", async (_, c) =>
    {
        await InjectAsync(c, 5, 1000);
        await InjectAsync(c, 4, 1300);
        await InjectAsync(c, 0, 2501);

        foreach (var day in new[] { 3, 2, 1 })
        {
            var missed = (await InjectedAsync(c, day))!;
            (missed.Volume, missed.IsEstimated).ShouldBe((300.25m, true));
        }

        var last = (await InjectedAsync(c, 0))!;
        (last.Volume, last.IsEstimated, last.DaysCovered).ShouldBe((300.25m, true, 4));
        (await InjectedAsync(c, 4))!.IsEstimated.ShouldBeFalse();

        await InjectAsync(c, 2, 1800);
        ((await InjectedAsync(c, 3))!.Volume, (await InjectedAsync(c, 2))!.Volume).ShouldBe((250m, 250m));
        ((await InjectedAsync(c, 1))!.Volume, (await InjectedAsync(c, 0))!.Volume).ShouldBe((350.5m, 350.5m));
        (await InjectedAsync(c, 2))!.DaysCovered.ShouldBe(2);
    });

    [Fact]
    public Task Removing_readings_re_shares_the_gap_and_removing_the_first_makes_the_next_the_first() => RunAsync("inj-remove", async (_, c) =>
    {
        await InjectAsync(c, 3, 1000);
        await InjectAsync(c, 2, 1300);
        await InjectAsync(c, 1, 1500);

        await UninjectAsync(c, 2);
        ((await InjectedAsync(c, 2))!.Volume, (await InjectedAsync(c, 2))!.IsEstimated, (await InjectedAsync(c, 1))!.Volume).ShouldBe((250m, true, 250m));

        await UninjectAsync(c, 3);
        (await InjectedAsync(c, 3)).ShouldBeNull();
        (await InjectedAsync(c, 2)).ShouldBeNull();
        var only = (await InjectedAsync(c, 1))!;
        (only.Volume, only.IsEstimated, only.DaysCovered).ShouldBe((0m, false, 1));

        await UninjectAsync(c, 1);
        (await Volumes.GetCountAsync()).ShouldBe(0);
        (await Injection.RemoveAsync(c, InjectionProduct.Water, Day(1), false)).ShouldBeFalse();
    });

    [Fact]
    public Task A_replaced_meter_is_an_ordinary_day_with_its_adjustment_and_negative_without() => RunAsync("inj-replaced", async (_, c) =>
    {
        await InjectAsync(c, 2, 88950);
        await InjectAsync(c, 1, 210, adjustment: 88950);
        (await InjectedAsync(c, 1))!.Volume.ShouldBe(210);

        // Forgotten: the day is negative, and stored as it is so it can be seen and put right.
        await InjectAsync(c, 0, 5);
        (await InjectedAsync(c, 0))!.Volume.ShouldBe(-205);
    });

    [Fact]
    public Task Two_products_on_a_completion_are_separate_meters() => RunAsync("inj-products", async (_, c) =>
    {
        await InjectAsync(c, 3, 1000);
        await InjectAsync(c, 2, 1300);
        await InjectAsync(c, 1, 1600);
        await InjectAsync(c, 3, 20000, product: InjectionProduct.CarbonDioxide);
        await InjectAsync(c, 1, 20820, product: InjectionProduct.CarbonDioxide);

        // The CO2 meter was not read two days ago; the water meter was. Only CO2 is estimated.
        var water = (await InjectedAsync(c, 2))!;
        (water.Volume, water.IsEstimated).ShouldBe((300m, false));
        var gas = (await InjectedAsync(c, 2, InjectionProduct.CarbonDioxide))!;
        (gas.Volume, gas.IsEstimated).ShouldBe((410m, true));
        (await Volumes.GetCountAsync()).ShouldBe(6);

        await UninjectAsync(c, 3, InjectionProduct.CarbonDioxide);
        (await InjectedAsync(c, 2, InjectionProduct.CarbonDioxide)).ShouldBeNull();
        (await InjectedAsync(c, 2))!.Volume.ShouldBe(300);
    });

    [Fact]
    public Task A_reading_that_cannot_be_right_is_refused_and_a_closed_day_is_kept() => RunAsync("inj-refusals", async (b, _) =>
    {
        var onBattery = (await AddWellAsync(b, "15", new AssignmentValues(b.Active, b.Injection, BatteryId: b.BatteryId))).completion;
        await InjectAsync(onBattery, 6, 100);
        await CloseAsync(b.BatteryId, 5);
        const InjectionProduct water = InjectionProduct.Water;

        (await CodeAsync(() => Injection.SetAsync(onBattery, water, Today.AddDays(1), new InjectionValues(1), true))).ShouldBe("WellStrap:Gauging:FutureDate");
        (await CodeAsync(() => Injection.SetAsync(onBattery, water, Day(1), new InjectionValues(-1), true))).ShouldBe("WellStrap:Gauging:NegativeValue");
        (await CodeAsync(() => Injection.SetAsync(onBattery, water, Day(1), new InjectionValues(1, 0, -5), true))).ShouldBe("WellStrap:Gauging:NegativeValue");
        (await CodeAsync(() => Injection.SetAsync(onBattery, water, Day(1), new InjectionValues(100_000_000_000_000m), true))).ShouldBe("WellStrap:Gauging:OutOfRange");
        (await CodeAsync(() => Injection.SetAsync(onBattery, (InjectionProduct)9, Day(1), new InjectionValues(1), true))).ShouldBe("WellStrap:Gauging:OutOfRange");
        (await CodeAsync(() => Injection.SetAsync(onBattery, water, Day(5), new InjectionValues(200), false))).ShouldBe("WellStrap:Gauging:PeriodClosed");
        (await CodeAsync(() => Injection.RemoveAsync(onBattery, water, Day(6), false))).ShouldBe("WellStrap:Gauging:PeriodClosed");

        await Injection.SetAsync(onBattery, water, Day(5), new InjectionValues(200), true);
        await Injection.SetAsync(onBattery, water, Day(4), new InjectionValues(300), false);
        (await Readings.GetCountAsync()).ShouldBe(3);
        await InjectionCalculator.RebuildAsync(onBattery.Id);
        (await InjectedAsync(onBattery, 4))!.Volume.ShouldBe(100);
    });

    [Fact]
    public Task A_rebuild_after_a_run_of_mixed_saves_changes_nothing() => RunAsync("inj-mixed", async (_, c) =>
    {
        var random = new Random(20261208);
        var products = new[] { InjectionProduct.Water, InjectionProduct.CarbonDioxide };
        for (var step = 0; step < 60; step++)
        {
            var product = products[random.Next(2)];
            var day = random.Next(0, 14);
            if (random.Next(0, 4) == 0)
            {
                await UninjectAsync(c, day, product);
            }
            else
            {
                await InjectAsync(c, day, random.Next(0, 9000), random.Next(-30, 30), product);
            }

            (await InjectionCalculator.MatchesRebuildAsync(c.Id)).ShouldBeTrue($"after step {step}");
        }

        (await Volumes.GetCountAsync()).ShouldBeGreaterThan(10);

        // Tampering shows, and a rebuild puts it right.
        await Volumes.DeleteAsync((await Volumes.GetListAsync()).First(), autoSave: true);
        (await InjectionCalculator.MatchesRebuildAsync(c.Id)).ShouldBeFalse();
        (await InjectionCalculator.RebuildAsync(c.Id)).ShouldBe(1);
    });

    [Fact]
    public async Task Injection_of_one_tenant_is_not_visible_from_another()
    {
        var one = await NewTenantAsync("inj-iso-one");
        var two = await NewTenantAsync("inj-iso-two");
        await InTenantAsync(one, async () =>
        {
            var c = await AddInjectorAsync(await SeedBasicsAsync(), "14");
            await InjectAsync(c, 2, 100);
            await InjectAsync(c, 1, 200);
        });
        await InTenantAsync(two, async () =>
        {
            (await Readings.GetCountAsync()).ShouldBe(0);
            (await Volumes.GetCountAsync()).ShouldBe(0);
        });
        await InTenantAsync(one, async () => (await Volumes.GetCountAsync()).ShouldBe(2));
    }
}
