using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Production;

/// <summary>
/// Keeps the stored allocations equal to what the rule gives. For every day a battery has a production
/// figure, it works out who took part, what each shared by and what each got, and makes the stored
/// rows match. Whoever changes an input (a gauge, a test, a well's status or battery) calls it for the
/// days that input touches. Days on or before the battery's closed-through date are left alone unless
/// asked for. A rebuild of a battery from scratch gives the same rows, which
/// <see cref="MatchesRebuildAsync"/> checks.
/// </summary>
public class AllocationCalculator : DomainService
{
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<BatteryDailyProduction, Guid> _production;
    private readonly IRepository<WellDailyAllocation, Guid> _wellDays;
    private readonly IRepository<BatteryAllocationDay, Guid> _batteryDays;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<CompletionAssignment, Guid> _assignments;
    private readonly IRepository<CompletionStatus, Guid> _statuses;
    private readonly IRepository<CompletionClass, Guid> _classes;
    private readonly IRepository<WellTest, Guid> _tests;
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly DowntimeReader _downtime;

    public AllocationCalculator(
        IRepository<Battery, Guid> batteries,
        IRepository<BatteryDailyProduction, Guid> production,
        IRepository<WellDailyAllocation, Guid> wellDays,
        IRepository<BatteryAllocationDay, Guid> batteryDays,
        IRepository<Completion, Guid> completions,
        IRepository<CompletionAssignment, Guid> assignments,
        IRepository<CompletionStatus, Guid> statuses,
        IRepository<CompletionClass, Guid> classes,
        IRepository<WellTest, Guid> tests,
        IRepository<Well, Guid> wells,
        IRepository<Lease, Guid> leases,
        DowntimeReader downtime)
    {
        _downtime = downtime;
        _batteries = batteries;
        _production = production;
        _wellDays = wellDays;
        _batteryDays = batteryDays;
        _completions = completions;
        _assignments = assignments;
        _statuses = statuses;
        _classes = classes;
        _tests = tests;
        _wells = wells;
        _leases = leases;
    }

    /// <summary>
    /// Works out the battery's allocations for the days from <paramref name="from"/> through
    /// <paramref name="to"/> again. Answers how many stored rows had to be added, changed or removed.
    /// </summary>
    public Task<int> DaysChangedAsync(Guid batteryId, DateOnly from, DateOnly to, bool includeClosed = false) =>
        SyncAsync(batteryId, from, to, includeClosed, false);

    /// <summary>
    /// The battery's production figures for the days were worked out again. Open days are allocated again.
    /// A closed day is too, but only when its own figure is no longer the one it was shared out of: someone
    /// allowed to change a closed day did, and its wells must still add up to it.
    /// </summary>
    public async Task ProductionChangedAsync(Guid batteryId, DateOnly from, DateOnly to)
    {
        await SyncAsync(batteryId, from, to, false, false);
        var closedThrough = (await _batteries.FindAsync(batteryId))?.ClosedThrough;
        if (closedThrough == null || from > closedThrough.Value)
        {
            return;
        }

        var end = to < closedThrough.Value ? to : closedThrough.Value;
        var figures = (await _production.GetListAsync(x => x.BatteryId == batteryId && x.Date >= from && x.Date <= end))
            .ToDictionary(x => x.Date, x => (x.Oil, x.Water, x.Gas));
        var shared = (await _batteryDays.GetListAsync(x => x.BatteryId == batteryId && x.Date >= from && x.Date <= end))
            .ToDictionary(x => x.Date, x => (x.Oil, x.Water, x.Gas));
        foreach (var date in figures.Keys.Union(shared.Keys).OrderBy(x => x).ToList())
        {
            if (!figures.TryGetValue(date, out var figure) || !shared.TryGetValue(date, out var was) || figure != was)
            {
                await SyncAsync(batteryId, date, date, true, false);
            }
        }
    }

    /// <summary>Something changed for the battery from a day on: every later day is worked out again.</summary>
    public Task<int> BatteryChangedAsync(Guid batteryId, DateOnly from) => SyncAsync(batteryId, from, DateOnly.MaxValue, false, false);

    /// <summary>
    /// Something changed that can touch any battery, such as what a status means. Closed days are left
    /// alone unless asked for, which is for days that were closed before they were ever allocated.
    /// </summary>
    public async Task<int> AllChangedAsync(bool includeClosed = false)
    {
        var differences = 0;
        foreach (var battery in await _batteries.GetListAsync())
        {
            differences += await SyncAsync(battery.Id, DateOnly.MinValue, DateOnly.MaxValue, includeClosed, false);
        }

        return differences;
    }

    /// <summary>Works out every open day of the battery again. Answers how many stored rows differed: none, when all was well.</summary>
    public Task<int> RebuildAsync(Guid batteryId) => SyncAsync(batteryId, DateOnly.MinValue, DateOnly.MaxValue, false, false);

    /// <summary>True when a rebuild would change nothing.</summary>
    public async Task<bool> MatchesRebuildAsync(Guid batteryId) =>
        await SyncAsync(batteryId, DateOnly.MinValue, DateOnly.MaxValue, false, true) == 0;

    private async Task<int> SyncAsync(Guid batteryId, DateOnly from, DateOnly to, bool includeClosed, bool dryRun)
    {
        var battery = await _batteries.FindAsync(batteryId);
        if (battery == null)
        {
            return 0;
        }

        if (!includeClosed && battery.ClosedThrough != null && from <= battery.ClosedThrough.Value)
        {
            from = battery.ClosedThrough.Value.AddDays(1);
        }

        if (from > to)
        {
            return 0;
        }

        var (wellDays, batteryDays) = await WorkOutAsync(batteryId, from, to);

        // A completion that came from another battery may still have that battery's rows on days that are now this one's.
        var keys = wellDays.Select(x => (x.CompletionId, x.Date)).ToHashSet();
        var completionIds = wellDays.Select(x => x.CompletionId).Distinct().ToList();
        var storedWellDays = (await _wellDays.GetListAsync(x =>
                x.Date >= from && x.Date <= to && (x.BatteryId == batteryId || completionIds.Contains(x.CompletionId))))
            .Where(x => x.BatteryId == batteryId || keys.Contains((x.CompletionId, x.Date)))
            .ToList();
        var storedBatteryDays = await _batteryDays.GetListAsync(x => x.BatteryId == batteryId && x.Date >= from && x.Date <= to);

        var differences = 0;
        differences += await SyncAsync(
            _wellDays, storedWellDays, wellDays, x => (x.CompletionId, x.Date), x => (x.CompletionId, x.Date), x => x.ToDay(),
            (row, day) => row.Set(day), day => new WellDailyAllocation(GuidGenerator.Create(), day, CurrentTenant.Id), dryRun);
        differences += await SyncAsync(
            _batteryDays, storedBatteryDays, batteryDays, x => x.Date, x => x.Date, x => x.ToDay(),
            (row, day) => row.Set(day), day => new BatteryAllocationDay(GuidGenerator.Create(), batteryId, day, CurrentTenant.Id), dryRun);
        return differences;
    }

    /// <summary>The rule applied to every day in the range that the battery has a production figure for.</summary>
    private async Task<(List<WellDay> Wells, List<BatteryAllocation> Days)> WorkOutAsync(Guid batteryId, DateOnly from, DateOnly to)
    {
        var wellDays = new List<WellDay>();
        var batteryDays = new List<BatteryAllocation>();
        var production = await _production.GetListAsync(x => x.BatteryId == batteryId && x.Date >= from && x.Date <= to);
        if (production.Count == 0)
        {
            return (wellDays, batteryDays);
        }

        var lastDay = production.Max(x => x.Date);
        var ids = (await _assignments.GetListAsync(x => x.BatteryId == batteryId)).Select(x => x.CompletionId).Distinct().ToList();
        var completions = await _completions.GetListAsync(x => ids.Contains(x.Id), includeDetails: true);
        var names = await NamesAsync(completions);
        var statuses = (await _statuses.GetListAsync()).ToDictionary(x => x.Id);
        var producingClasses = (await _classes.GetListAsync(x => x.IsProducing)).Select(x => x.Id).ToHashSet();
        var tests = (await _tests.GetListAsync(x => ids.Contains(x.CompletionId) && x.Date <= lastDay))
            .GroupBy(x => x.CompletionId).ToDictionary(x => x.Key, x => x.OrderByDescending(t => t.Date).ToList());

        // Every well's downtime over the whole range, read once.
        var down = await _downtime.IntervalsAsync(completions.Select(x => x.WellId).Distinct().ToList(), production.Min(x => x.Date), lastDay);
        // Hours are real hours in the tenant's zone, so the two days a year the clocks change are 23 and 25 hours long.
        var zone = LazyServiceProvider.LazyGetRequiredService<TenantClock>().Now.Zone;
        decimal HoursDown(Completion completion, DateOnly day) =>
            down.TryGetValue(completion.WellId, out var intervals) ? Downtime.HoursDown(intervals, day, zone) : 0;

        foreach (var figure in production.OrderBy(x => x.Date))
        {
            var date = figure.Date;
            var taking = new List<(Completion Completion, bool IsProducing, bool JustShutIn, WellTest? Basis, decimal HoursDown)>();
            foreach (var completion in completions)
            {
                var assignment = EntryDay.AssignmentOn(completion, date);
                if (assignment?.BatteryId != batteryId || !statuses.TryGetValue(assignment.StatusId, out var status)
                                                       || !status.IncludeInAllocation
                                                       || (assignment.ClassId != null && !producingClasses.Contains(assignment.ClassId.Value)))
                {
                    continue;
                }

                var before = assignment.EffectiveDate == date ? EntryDay.AssignmentOn(completion, date.AddDays(-1)) : null;
                var justShutIn = !status.IsProducing && before != null && statuses.TryGetValue(before.StatusId, out var earlier)
                                 && earlier.IsProducing;

                // The latest test marked for allocation; a test that ran the whole of this very day counts regardless.
                var basis = tests.GetValueOrDefault(completion.Id)?.FirstOrDefault(x =>
                    x.Date <= date && (x.UseForAllocation || (x.Date == date && x.TestHours == 24)));
                taking.Add((completion, status.IsProducing, justShutIn, basis, HoursDown(completion, date)));
            }

            ProductResult Share(decimal battery, Func<WellTest, decimal> rate) => AllocationRules.Share(
                battery,
                taking.Select(x => new Participant(
                    x.Completion.Id, names[x.Completion.Id], x.IsProducing, x.JustShutIn, x.Basis == null ? null : rate(x.Basis),
                    x.Basis != null && x.Basis.Date == date && x.Basis.TestHours == 24, x.HoursDown, ZoneRules.HoursIn(zone, date))).ToList());

            var oil = Share(figure.Oil, x => x.OilRate);
            var water = Share(figure.Water, x => x.WaterRate);
            var gas = Share(figure.Gas, x => x.GasRate);

            batteryDays.Add(new BatteryAllocation(
                date, figure.Oil, figure.Water, figure.Gas, oil.Status, water.Status, gas.Status, taking.Count, taking.Count(x => x.IsProducing),
                Math.Max(oil.LackingTest, Math.Max(water.LackingTest, gas.LackingTest)),
                oil.EffectiveTotal, water.EffectiveTotal, gas.EffectiveTotal));
            foreach (var (completion, isProducing, _, basis, hoursDown) in taking)
            {
                var id = completion.Id;
                (decimal Volume, decimal Share)? Of(ProductResult result) => result.Wells.TryGetValue(id, out var got) ? got : null;
                wellDays.Add(new WellDay(
                    id, batteryId, date, Of(oil)?.Volume, Of(water)?.Volume, Of(gas)?.Volume, Of(oil)?.Share, Of(water)?.Share,
                    Of(gas)?.Share, basis?.Date, basis?.OilRate, basis?.WaterRate, basis?.GasRate, isProducing, Math.Round(hoursDown, 2)));
            }
        }

        return (wellDays, batteryDays);
    }

    /// <summary>Lease, well number and completion number: enough to settle a tie the same way every time.</summary>
    private async Task<Dictionary<Guid, string>> NamesAsync(List<Completion> completions)
    {
        var wellIds = completions.Select(x => x.WellId).Distinct().ToList();
        var wells = (await _wells.GetListAsync(x => wellIds.Contains(x.Id))).ToDictionary(x => x.Id);
        var leaseIds = wells.Values.Select(x => x.LeaseId).Distinct().ToList();
        var leases = (await _leases.GetListAsync(x => leaseIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);
        return completions.ToDictionary(x => x.Id, x =>
            wells.TryGetValue(x.WellId, out var well)
                ? $"{leases.GetValueOrDefault(well.LeaseId)} # {well.WellNumber} {x.Number:000}"
                : x.Id.ToString());
    }

    /// <summary>
    /// Makes the stored rows equal the wanted values: changes the rows that differ, adds the missing and
    /// removes the rest. Answers how many rows differed; with <paramref name="dryRun"/> it only counts.
    /// </summary>
    private static async Task<int> SyncAsync<TRow, TValue, TKey>(
        IRepository<TRow, Guid> repository, List<TRow> existing, List<TValue> desired,
        Func<TRow, TKey> keyOfRow, Func<TValue, TKey> keyOfValue, Func<TRow, TValue> valueOfRow,
        Action<TRow, TValue> set, Func<TValue, TRow> create, bool dryRun)
        where TRow : class, Volo.Abp.Domain.Entities.IEntity<Guid>
        where TKey : notnull
        where TValue : notnull
    {
        var differences = 0;
        var wanted = desired.ToDictionary(keyOfValue);
        var stored = new HashSet<TKey>();
        var changed = new List<TRow>();
        var gone = new List<TRow>();
        foreach (var row in existing)
        {
            var key = keyOfRow(row);
            stored.Add(key);
            if (!wanted.TryGetValue(key, out var value))
            {
                differences++;
                gone.Add(row);
            }
            else if (!valueOfRow(row).Equals(value))
            {
                differences++;
                if (!dryRun)
                {
                    set(row, value);
                    changed.Add(row);
                }
            }
        }

        var added = desired.Where(x => !stored.Contains(keyOfValue(x))).ToList();
        differences += added.Count;
        if (dryRun)
        {
            return differences;
        }

        // Removals first, so a row that moved to another key never meets its old self.
        if (gone.Count > 0)
        {
            await repository.DeleteManyAsync(gone, autoSave: true);
        }

        if (changed.Count > 0)
        {
            await repository.UpdateManyAsync(changed, autoSave: true);
        }

        if (added.Count > 0)
        {
            await repository.InsertManyAsync(added.Select(create).ToList(), autoSave: true);
        }

        return differences;
    }
}
