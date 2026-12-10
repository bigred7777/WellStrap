using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Production;

/// <summary>
/// Says which battery days an event can have moved, and has them allocated again. Called in the same
/// save as the event, after it has been written. (A change to a battery's own production figure does
/// not come through here: the gauging calculator tells the allocation calculator itself.)
/// </summary>
public class AllocationTriggers : DomainService
{
    private readonly AllocationCalculator _calculator;
    private readonly IRepository<WellTest, Guid> _tests;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<CompletionAssignment, Guid> _assignments;

    public AllocationTriggers(
        AllocationCalculator calculator,
        IRepository<WellTest, Guid> tests,
        IRepository<Completion, Guid> completions,
        IRepository<CompletionAssignment, Guid> assignments)
    {
        _calculator = calculator;
        _tests = tests;
        _completions = completions;
        _assignments = assignments;
    }

    /// <summary>
    /// A test of the completion on the date was added, changed or removed. It can only matter from its own
    /// date up to the day before the completion's next test that is used for allocation, on whichever
    /// batteries the completion flowed to in that time.
    /// </summary>
    public async Task TestChangedAsync(Completion completion, DateOnly testDate)
    {
        var id = completion.Id;
        var query = (await _tests.GetQueryableAsync())
            .Where(x => x.CompletionId == id && x.Date > testDate && x.UseForAllocation).OrderBy(x => x.Date).Select(x => (DateOnly?)x.Date);
        var next = await AsyncExecuter.FirstOrDefaultAsync(query);
        var to = next?.AddDays(-1) ?? DateOnly.MaxValue;

        // Every assignment in force at some point from the test's date through the last day it can matter.
        var inForce = completion.Assignments.Where(x => x.EffectiveDate <= to && x.EffectiveDate > testDate).ToList();
        var atStart = EntryDay.AssignmentOn(completion, testDate);
        if (atStart != null)
        {
            inForce.Add(atStart);
        }

        foreach (var batteryId in inForce.Where(x => x.BatteryId != null).Select(x => x.BatteryId!.Value).Distinct().ToList())
        {
            await _calculator.DaysChangedAsync(batteryId, testDate, to);
        }
    }

    /// <summary>The batteries the completions have ever flowed to. Asked before a change that may remove some of that history.</summary>
    public async Task<List<Guid>> BatteriesOfAsync(IReadOnlyCollection<Guid> completionIds) =>
        (await _assignments.GetListAsync(x => completionIds.Contains(x.CompletionId) && x.BatteryId != null))
        .Select(x => x.BatteryId!.Value).Distinct().ToList();

    /// <summary>
    /// The completion's history of status, class or battery changed from a date on (a change recorded,
    /// corrected or removed; the completion added or deleted). Every battery it flowed to before or flows
    /// to now is worked out again from that date.
    /// </summary>
    public async Task AssignmentsChangedAsync(Guid completionId, DateOnly from, IEnumerable<Guid> batteriesBefore)
    {
        var now = await BatteriesOfAsync(new[] { completionId });
        await BatteriesChangedAsync(batteriesBefore.Union(now), from);
    }

    /// <summary>
    /// When a well was down changed for the days from <paramref name="from"/> through <paramref name="to"/>.
    /// Every battery a completion of the well has flowed to is worked out again for those days. Closed
    /// days are left as they are: an event never reaches into a closed period.
    /// </summary>
    public async Task WellDowntimeChangedAsync(Guid wellId, DateOnly from, DateOnly to)
    {
        var completions = (await _completions.GetListAsync(x => x.WellId == wellId, includeDetails: false)).Select(x => x.Id).ToList();
        foreach (var batteryId in await BatteriesOfAsync(completions))
        {
            await _calculator.DaysChangedAsync(batteryId, from, to);
        }
    }

    public async Task BatteriesChangedAsync(IEnumerable<Guid> batteryIds, DateOnly from)
    {
        foreach (var batteryId in batteryIds.Distinct().ToList())
        {
            await _calculator.BatteryChangedAsync(batteryId, from);
        }
    }

    /// <summary>What a status or a class means for allocation changed: any battery may be touched.</summary>
    public Task FlagsChangedAsync() => _calculator.AllChangedAsync();
}
