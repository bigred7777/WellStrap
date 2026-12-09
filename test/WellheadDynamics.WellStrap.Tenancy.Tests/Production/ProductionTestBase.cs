using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Tenancy.Gauging;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Tenancy.Production;

/// <summary>Helpers for tests of allocation: wells with tests on a battery that made something.</summary>
public abstract class ProductionTestBase : GaugingTestBase
{
    protected AllocationCalculator Allocations => GetRequiredService<AllocationCalculator>();

    /// <summary>A test typed as daily rates, the way the test sheet stores one.</summary>
    protected async Task TestAsync(Completion completion, int daysAgo, decimal oil, decimal water = 0, decimal gas = 0, bool use = true)
    {
        await Tests.SetAsync(completion, Day(daysAgo), new WellTestValues(Oil: oil, Water: water, Gas: gas, UseForAllocation: use), true);
    }

    /// <summary>A test of what was measured over a number of hours.</summary>
    protected async Task TestOverAsync(Completion completion, int daysAgo, decimal hours, decimal oil, bool use = true)
    {
        await Tests.SetAsync(completion, Day(daysAgo), new WellTestValues(TestHours: hours, Oil: oil, UseForAllocation: use), true);
    }

    protected async Task<WellDailyAllocation?> WellDayAsync(Completion completion, int daysAgo)
    {
        var date = Day(daysAgo);
        return await GetRequiredService<IRepository<WellDailyAllocation, Guid>>()
            .FirstOrDefaultAsync(x => x.CompletionId == completion.Id && x.Date == date);
    }

    protected async Task<BatteryAllocationDay?> BatteryDayAsync(Guid batteryId, int daysAgo)
    {
        var date = Day(daysAgo);
        return await GetRequiredService<IRepository<BatteryAllocationDay, Guid>>()
            .FirstOrDefaultAsync(x => x.BatteryId == batteryId && x.Date == date);
    }

    /// <summary>The oil each of the completions was allocated on a day; null where a completion has no row or no figure.</summary>
    protected async Task<decimal?[]> OilAsync(int daysAgo, params Completion[] completions)
    {
        var result = new List<decimal?>();
        foreach (var completion in completions)
        {
            result.Add((await WellDayAsync(completion, daysAgo))?.Oil);
        }

        return result.ToArray();
    }

    /// <summary>Every stored well allocation of a battery adds up to its production, product by product, on allocated days.</summary>
    protected async Task<int> AllocatedDaysThatAddUpAsync(Guid batteryId)
    {
        var production = (await GetRequiredService<IRepository<BatteryDailyProduction, Guid>>().GetListAsync(x => x.BatteryId == batteryId))
            .ToDictionary(x => x.Date);
        var days = await GetRequiredService<IRepository<BatteryAllocationDay, Guid>>().GetListAsync(x => x.BatteryId == batteryId);
        var wells = (await GetRequiredService<IRepository<WellDailyAllocation, Guid>>().GetListAsync(x => x.BatteryId == batteryId)).ToLookup(x => x.Date);
        var checkedDays = 0;
        foreach (var day in days)
        {
            var figure = production[day.Date];
            var label = $"{batteryId} on {day.Date}";
            if (day.OilStatus == AllocationStatus.Allocated && wells[day.Date].Any())
            {
                Shouldly.ShouldBeTestExtensions.ShouldBe(wells[day.Date].Sum(x => x.Oil ?? 0), figure.Oil, label);
                checkedDays++;
            }

            if (day.WaterStatus == AllocationStatus.Allocated && wells[day.Date].Any())
            {
                Shouldly.ShouldBeTestExtensions.ShouldBe(wells[day.Date].Sum(x => x.Water ?? 0), figure.Water, label);
            }

            if (day.GasStatus == AllocationStatus.Allocated && wells[day.Date].Any())
            {
                Shouldly.ShouldBeTestExtensions.ShouldBe(wells[day.Date].Sum(x => x.Gas ?? 0), figure.Gas, label);
            }
        }

        return checkedDays;
    }
}
