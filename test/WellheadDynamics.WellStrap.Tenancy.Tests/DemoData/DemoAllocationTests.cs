using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Tenancy.Production;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

public class DemoAllocationTests : ProductionTestBase
{
    private IDemoDataAppService Demo => GetRequiredService<IDemoDataAppService>();

    private IProductionAppService Production => GetRequiredService<IProductionAppService>();

    [Fact]
    public async Task A_demo_load_ends_with_every_gauged_day_allocated_and_the_named_cases_in_place()
    {
        var tenant = await NewTenantAsync("demo-alloc");
        await InTenantAsync(tenant, () => Demo.LoadAsync());
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddAllocations.ShouldBeFalse();
            var batteries = await GetRequiredService<IRepository<Battery, Guid>>().GetListAsync();
            var home = batteries.Single(x => x.Name == "Mesa Verde Central");
            var away = batteries.Single(x => x.Name == "Cottonwood North");
            var days = await GetRequiredService<IRepository<BatteryAllocationDay, Guid>>().GetListAsync();
            static bool Allocated(BatteryAllocationDay x) =>
                x.OilStatus == AllocationStatus.Allocated && x.WaterStatus == AllocationStatus.Allocated && x.GasStatus == AllocationStatus.Allocated;

            // Every battery's stored allocations are what the rule gives, and its wells add up to it.
            var addedUp = 0;
            foreach (var battery in batteries)
            {
                (await Allocations.MatchesRebuildAsync(battery.Id)).ShouldBeTrue(battery.Name);
                addedUp += await AllocatedDaysThatAddUpAsync(battery.Id);
            }

            addedUp.ShouldBeGreaterThan(900);

            // The only days that could not be shared out are the ones the new zone waited for its first test.
            var waitedFrom = Today.AddDays(-DemoDataPlanBuilder.NewZoneDaysAgo);
            var firstTest = Today.AddDays(-DemoTestPlanBuilder.FirstTestDaysAgo);
            var not = days.Where(x => !Allocated(x)).ToList();
            not.ShouldAllBe(x => x.BatteryId == home.Id && x.Date >= waitedFrom && x.Date < firstTest);
            not.ShouldAllBe(x => x.OilStatus == AllocationStatus.NoTest && x.LackingTest == 1);
            not.Count.ShouldBe(DemoDataPlanBuilder.NewZoneDaysAgo - DemoTestPlanBuilder.FirstTestDaysAgo);

            var wells = await CaseWellsAsync();
            var rows = await GetRequiredService<IRepository<WellDailyAllocation, Guid>>().GetListAsync();
            async Task<List<WellDailyAllocation>> RowsOfAsync(string number, int completion = 1)
            {
                var id = (await GetRequiredService<IRepository<Completion, Guid>>().GetListAsync(x => x.WellId == wells[number].Id))
                    .Single(x => x.Number == completion).Id;
                return rows.Where(x => x.CompletionId == id).OrderBy(x => x.Date).ToList();
            }

            // Moved to another battery for twenty days and back.
            var moved = await RowsOfAsync(DemoDataPlanBuilder.MovedCase);
            var left = Today.AddDays(-DemoDataPlanBuilder.MovedAwayDaysAgo);
            var back = Today.AddDays(-DemoDataPlanBuilder.MovedBackDaysAgo);
            moved.Count.ShouldBeGreaterThan(80);
            moved.ShouldAllBe(x => x.BatteryId == (x.Date >= left && x.Date < back ? away.Id : home.Id));
            moved.Count(x => x.BatteryId == away.Id).ShouldBe(20);
            moved.Where(x => x.BatteryId == away.Id).ShouldAllBe(x => x.Oil > 0);

            // Shut in for a week: there, not producing, allocated nothing.
            var shutIn = await RowsOfAsync(DemoDataPlanBuilder.ShutInCase);
            var down = shutIn.Where(x => !x.IsProducing).ToList();
            down.Select(x => x.Date).ShouldBe(Enumerable.Range(0, 7).Select(x => Today.AddDays(-DemoDataPlanBuilder.ShutInDaysAgo + x)));
            // (Two of those days fall in the new zone's wait, when the battery was not shared out at all.)
            down.ShouldAllBe(x => x.Date >= waitedFrom ? x.Oil == null : x.Oil == 0 && x.Water == 0 && x.Gas == 0);
            down.Count(x => x.Oil == 0).ShouldBe(5);
            // On the other days it shares in whatever its battery made.
            shutIn.Where(x => x.IsProducing).Sum(x => x.Oil ?? 0).ShouldBeGreaterThan(100);

            // The new zone: no rows before it was opened, empty ones while it waited, volumes since its first test.
            var zone = await RowsOfAsync(DemoDataPlanBuilder.NewZoneCase, 2);
            zone[0].Date.ShouldBe(waitedFrom);
            zone.Where(x => x.Date < firstTest).ShouldAllBe(x => x.Oil == null && x.TestDate == null);
            zone.Where(x => x.Date >= firstTest).ShouldAllBe(x => x.Oil > 0 && x.TestDate != null);

            // And the screens' service sees the month.
            var month = await Production.GetMonthAsync(new GetMonthInput { Month = Today.AddDays(-1).ToString("yyyy-MM") });
            month.Batteries.Count.ShouldBe(12);
            month.Batteries.Where(x => x.DaysGauged > 0).ShouldAllBe(x => x.Oil > 0 && x.Wells > 0);
            var well = await Production.GetForWellAsync(wells[DemoDataPlanBuilder.MovedCase].Id);
            well.Recent.Count.ShouldBeGreaterThan(80);
            well.Months.SelectMany(x => x.BatteryNames).Distinct().OrderBy(x => x).ShouldBe(new[] { "Cottonwood North", "Mesa Verde Central" });
        });
    }

    private async Task<Dictionary<string, Well>> CaseWellsAsync()
    {
        var lease = await GetRequiredService<IRepository<Lease, Guid>>().GetAsync(x => x.Name == DemoDataPlanBuilder.CaseLease);
        return (await GetRequiredService<IRepository<Well, Guid>>().GetListAsync(x => x.LeaseId == lease.Id)).ToDictionary(x => x.WellNumber);
    }

    [Fact]
    public async Task Add_allocations_shares_out_what_a_tenant_gauged_before_this_stage()
    {
        var tenant = await NewTenantAsync("alloc-add");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            (await Demo.GetStatusAsync()).CanAddAllocations.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddAllocationsAsync())).Code.ShouldBe("WellStrap:DemoData:NothingToAllocate");

            var one = (await AddWellAsync(b, "1")).completion;
            var two = (await AddWellAsync(b, "2")).completion;
            await TestAsync(one, 30, 1);
            await TestAsync(two, 30, 3);
            await DirectAsync(b.BatteryId, 3, 40, 0, 0);
            await DirectAsync(b.BatteryId, 2, 44, 0, 0);
            await CloseAsync(b.BatteryId, 3);
            // As an upgrade leaves it: gauged and tested, with nothing shared out yet.
            await GetRequiredService<IRepository<WellDailyAllocation, Guid>>().DeleteAsync(x => true, autoSave: true);
            await GetRequiredService<IRepository<BatteryAllocationDay, Guid>>().DeleteAsync(x => true, autoSave: true);
            (await Demo.GetStatusAsync()).CanAddAllocations.ShouldBeTrue();

            await Demo.AddAllocationsAsync();

            (await OilAsync(3, one, two)).ShouldBe(new decimal?[] { 10m, 30m });
            (await OilAsync(2, one, two)).ShouldBe(new decimal?[] { 11m, 33m });
            (await Demo.GetStatusAsync()).CanAddAllocations.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddAllocationsAsync())).Code.ShouldBe("WellStrap:DemoData:AllocationsAlreadyLoaded");
        });
    }

    [Fact]
    public async Task Adding_demo_tests_to_a_tenant_that_has_gauging_shares_its_days_out()
    {
        var tenant = await NewTenantAsync("alloc-tests");
        var today = DateOnly.FromDateTime(DateTime.Now);
        await InTenantAsync(tenant, () => GetRequiredService<DemoDataLoader>().LoadAsync(DemoDataPlanBuilder.Build(today)));
        await InTenantAsync(tenant, () => Demo.AddGaugingAsync());
        await InTenantAsync(tenant, async () =>
        {
            // Gauged, and nobody tested: every day waits for tests.
            var days = await GetRequiredService<IRepository<BatteryAllocationDay, Guid>>().GetListAsync();
            days.Count.ShouldBeGreaterThan(900);
            days.Count(x => x.OilStatus == AllocationStatus.NoTest).ShouldBeGreaterThan(800);
            await Demo.AddTestsAsync();
        });
        await InTenantAsync(tenant, async () =>
        {
            var days = await GetRequiredService<IRepository<BatteryAllocationDay, Guid>>().GetListAsync();
            days.Count(x => x.OilStatus == AllocationStatus.NoTest).ShouldBe(DemoDataPlanBuilder.NewZoneDaysAgo - DemoTestPlanBuilder.FirstTestDaysAgo);
            days.Count(x => x.OilStatus == AllocationStatus.Allocated).ShouldBeGreaterThan(900);
        });
    }
}
