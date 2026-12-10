using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Tenancy.Wells.Events;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Tenancy.JobCosts;

public abstract class JobCostTestBase : WellEventTestBase
{
    protected IJobCostsAppService Service => GetRequiredService<IJobCostsAppService>();
    protected IWellEventsAppService EventService => GetRequiredService<IWellEventsAppService>();
    protected IJobCostListsAppService Lists => GetRequiredService<IJobCostListsAppService>();

    protected async Task<Guid> ExpenseAsync(string name) => (await Lists.GetExpenseItemsAsync(true)).Items.Single(x => x.Name == name).Id;

    protected async Task<SaveCostDto> CostAsync(string item, decimal amount, Guid? company = null, string? comment = null) =>
        new() { ExpenseItemId = await ExpenseAsync(item), Amount = amount, ServiceCompanyId = company, Comment = comment };

    protected record Job(Guid EventId, Guid Day1, Guid Day2);

    /// <summary>A job on a well with two days of log and no costs yet.</summary>
    protected async Task<Job> JobAsync(Guid wellId, string summary = "Pump change", string? afe = null, decimal? amount = null)
    {
        var e = await EventService.CreateAsync(wellId, new SaveWellEventDto { Category = WellEventCategory.Subsurface, Summary = summary });
        e = await EventService.AddDayAsync(e.Id, new SaveWellEventDayDto { WorkDate = new DateOnly(2026, 6, 2), Hours = 9.5m });
        e = await EventService.AddDayAsync(e.Id, new SaveWellEventDayDto { WorkDate = new DateOnly(2026, 6, 3), Hours = 3 });
        if (afe != null)
        {
            await Service.SetAfeAsync(e.Id, new SetAfeDto { AfeNumber = afe, AfeAmount = amount });
        }

        return new Job(e.Id, e.Days[0].Id, e.Days[1].Id);
    }

    /// <summary>The job of the stage's mockups, with its figures: AFE W-2611 for 28,000.00, two days, nine lines.</summary>
    protected async Task<Job> MockupJobAsync(Guid wellId)
    {
        var job = await JobAsync(wellId, afe: "W-2611", amount: 28000m);
        foreach (var (item, amount) in new[] { ("Rig time", 3325m), ("Downhole pump", 6480m), ("Rods", 1140m), ("Trucking", 650m), ("Supervision", 800m) })
        {
            await Service.AddCostAsync(job.EventId, job.Day1, await CostAsync(item, amount));
        }

        foreach (var (item, amount) in new[] { ("Rig time", 1050m), ("Chemicals", 975m), ("Supervision", 400m), ("Downhole pump", -1200m) })
        {
            await Service.AddCostAsync(job.EventId, job.Day2, await CostAsync(item, amount));
        }

        return job;
    }
}
