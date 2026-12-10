using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Production;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>
/// Saves and removes well events, keeping their rules. A well has at most one event that is down with
/// no back-on time; events that have both times may overlap, and their downtime is merged when counted.
/// </summary>
public class WellEventManager : DomainService
{
    /// <summary>How far ahead of the server's clock a time may be before it is called the future.</summary>
    private static readonly TimeSpan ClockGrace = TimeSpan.FromMinutes(5);

    private readonly IRepository<WellEvent, Guid> _events;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly IRepository<Well, Guid> _wells;
    private readonly DowntimeReader _downtime;
    private readonly AllocationTriggers _allocation;
    private readonly IRepository<EventCost, Guid> _costs;

    public WellEventManager(
        IRepository<WellEvent, Guid> events, IRepository<ListItem, Guid> items, IRepository<Well, Guid> wells, DowntimeReader downtime,
        AllocationTriggers allocation, IRepository<EventCost, Guid> costs)
    {
        _costs = costs;
        _downtime = downtime;
        _allocation = allocation;
        _events = events;
        _items = items;
        _wells = wells;
    }

    private DateOnly Today => DateOnly.FromDateTime(Clock.Now);

    public async Task<WellEvent> CreateAsync(Well well, WellEventValues values)
    {
        var id = GuidGenerator.Create();
        await CheckAsync(well.Id, id, values, null, null);
        var e = await _events.InsertAsync(new WellEvent(id, well.Id, values, Today, CurrentTenant.Id), autoSave: true);
        await DowntimeChangedAsync(e.WellId, null, Interval(e));
        return e;
    }

    public async Task UpdateAsync(WellEvent e, WellEventValues values)
    {
        // Checked before anything is set, so a refused change leaves the event as it was.
        await CheckAsync(e.WellId, e.Id, values, e.ReasonId, e.StatusId);
        var before = Interval(e);
        e.Set(values);
        await _events.UpdateAsync(e, autoSave: true);
        await DowntimeChangedAsync(e.WellId, before, Interval(e));
    }

    /// <summary>Changes only what is entered from the field; everything else on the event stays as it is.</summary>
    public async Task UpdateFieldAsync(WellEvent e, FieldEventValues values)
    {
        await CheckFieldAsync(e.WellId, e.Id, values, e.ReasonId);
        var before = Interval(e);
        e.SetField(values);
        await _events.UpdateAsync(e, autoSave: true);
        await DowntimeChangedAsync(e.WellId, before, Interval(e));
    }

    /// <summary>The quick mark: the well stopped producing at a time, for a reason.</summary>
    public async Task<WellEvent> MarkDownAsync(Well well, DateTime downFrom, Guid? reasonId, string? comments)
    {
        var reason = reasonId == null ? null : await _items.FindAsync(reasonId.Value);
        return await CreateAsync(well, new WellEventValues(
            WellEventCategory.Other, reason?.Name ?? "Down", reasonId, DownFrom: downFrom, Comments: comments));
    }

    public async Task MarkBackOnAsync(WellEvent e, DateTime backOn, string? comments)
    {
        if (!e.IsDown)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.WellEvents.NotDown);
        }

        var said = new[] { e.Comments, comments?.Trim() }.Where(x => !x.IsNullOrEmpty());
        await UpdateFieldAsync(e, new FieldEventValues(e.DownFrom, backOn, e.ReasonId, string.Join("\n", said)));
    }

    /// <summary>
    /// Removes the event with its log. Its cost lines go with it, which only someone who may edit job
    /// costs may cause: for anyone else an event that has costs is refused, saying how many.
    /// </summary>
    public async Task DeleteAsync(WellEvent e, bool mayRemoveCosts)
    {
        var costs = await _costs.GetListAsync(x => x.WellEventId == e.Id);
        if (costs.Count > 0 && !mayRemoveCosts)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.EventHasCosts).WithData("Count", costs.Count);
        }

        await _costs.DeleteManyAsync(costs, autoSave: true);
        await _events.DeleteAsync(e, autoSave: true);
        await DowntimeChangedAsync(e.WellId, Interval(e), null);
    }

    private static DownInterval? Interval(WellEvent e) => e.DownFrom == null ? null : new DownInterval(e.DownFrom.Value, e.BackOn);

    /// <summary>
    /// The well's downtime changed from one interval to another. The days either of them covers are
    /// allocated again, so that days no longer covered are put back as well as newly covered ones reduced.
    /// An interval with no end reaches every later day; the calculator only works on days that have a
    /// production figure, so that is bounded by what has been gauged.
    /// </summary>
    private async Task DowntimeChangedAsync(Guid wellId, DownInterval? before, DownInterval? after)
    {
        if (before == after)
        {
            return;
        }

        var touched = Downtime.DaysTouched(new[] { before, after }.Where(x => x != null).Select(x => x!.Value), DateOnly.MaxValue);
        if (touched != null)
        {
            await _allocation.WellDowntimeChangedAsync(wellId, touched.Value.From, touched.Value.To);
        }
    }

    public async Task<WellEventDay> SetDayAsync(WellEvent e, Guid? dayId, DateOnly workDate, decimal? hours, string? narrative)
    {
        var day = e.SetDay(dayId, GuidGenerator.Create(), workDate, hours, narrative);
        await _events.UpdateAsync(e, autoSave: true);
        return day;
    }

    /// <summary>Removes a line of the log, and its cost lines with it when the caller may remove those.</summary>
    public async Task RemoveDayAsync(WellEvent e, Guid dayId, bool mayRemoveCosts)
    {
        var costs = await _costs.GetListAsync(x => x.WellEventDayId == dayId);
        if (costs.Count > 0 && !mayRemoveCosts)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.DayHasCosts).WithData("Count", costs.Count);
        }

        await _costs.DeleteManyAsync(costs, autoSave: true);
        e.RemoveDay(dayId);
        await _events.UpdateAsync(e, autoSave: true);
    }

    /// <summary>The well's event that is down with no back-on time, if it has one.</summary>
    public Task<WellEvent?> OpenDowntimeAsync(Guid wellId) =>
        _events.FirstOrDefaultAsync(x => x.WellId == wellId && x.DownFrom != null && x.BackOn == null);

    /// <summary>The well's down intervals that cover any part of the days from <paramref name="from"/> through <paramref name="to"/>.</summary>
    public async Task<List<DownInterval>> IntervalsAsync(Guid wellId, DateOnly from, DateOnly to) =>
        (await _downtime.IntervalsAsync(new[] { wellId }, from, to)).GetValueOrDefault(wellId) ?? new List<DownInterval>();

    private async Task CheckAsync(Guid wellId, Guid id, WellEventValues values, Guid? reasonBefore, Guid? statusBefore)
    {
        await CheckFieldAsync(wellId, id, new FieldEventValues(values.DownFrom, values.BackOn, values.ReasonId, values.Comments), reasonBefore);
        await CheckItemAsync(values.StatusId, ListKind.EventStatus, "status", statusBefore);
        if (values.FailureDepth != null)
        {
            var deepest = (await _wells.GetAsync(wellId)).Wellbores.Max(x => x.TotalDepth);
            if (values.FailureDepth < 0 || (deepest != null && values.FailureDepth > deepest))
            {
                throw new BusinessException(WellStrapDomainErrorCodes.WellEvents.FailureDepthTooDeep);
            }
        }
    }

    private async Task CheckFieldAsync(Guid wellId, Guid id, FieldEventValues values, Guid? reasonBefore)
    {
        var latest = Clock.Now + ClockGrace;
        if (values.DownFrom > latest || values.BackOn > latest)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.WellEvents.TimeInFuture);
        }

        if (values.DownFrom != null && values.BackOn == null)
        {
            var other = await _events.FirstOrDefaultAsync(x => x.WellId == wellId && x.Id != id && x.DownFrom != null && x.BackOn == null);
            if (other != null)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.WellEvents.AlreadyDown)
                    .WithData("Summary", other.Summary).WithData("Since", other.DownFrom!.Value.ToString("MMM d, yyyy h:mm tt"));
            }
        }

        await CheckItemAsync(values.ReasonId, ListKind.EventReason, "reason", reasonBefore);
    }

    /// <summary>A list entry must exist, be of the right list, and be active unless it was already the value.</summary>
    private async Task CheckItemAsync(Guid? id, ListKind kind, string field, Guid? before)
    {
        if (id == null)
        {
            return;
        }

        var item = await _items.FindAsync(id.Value);
        if (item == null || item.Kind != kind)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.WellEvents.UnknownReference).WithData("Field", field);
        }

        if (!item.IsActive && id != before)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.WellEvents.InactiveReference).WithData("Field", field);
        }
    }
}
