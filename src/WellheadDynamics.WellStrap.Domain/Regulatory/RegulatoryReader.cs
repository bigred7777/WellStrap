using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Regulatory;

/// <summary>Oil or gas of a battery that carries no disposition code, and why.</summary>
public record UncodedVolume(Guid BatteryId, bool IsOil, DispositionSource Source, NoCodeReason Reason, string Label, decimal Volume);

/// <param name="Partial">Completions the caller may not see flowed here in the month, so the lines are not all of the battery.</param>
public record RegulatoryBatteryMonth(Guid BatteryId, IReadOnlyList<RegulatoryLine> Lines, bool Partial);

public record RegulatoryMonth(
    DateOnly First, DateOnly Last, IReadOnlyList<RegulatoryBatteryMonth> Batteries,
    IReadOnlyList<(Guid BatteryId, DateOnly Date)> DaysNotClosed, IReadOnlyList<(Guid BatteryId, DateOnly Date)> DaysNotAllocated,
    IReadOnlyList<UncodedVolume> Uncoded);

/// <summary>
/// Reads a month of the monthly statement from what is stored: battery days, meter volumes, run
/// tickets, direct entry and allocations. Nothing is kept: the statement is worked out each time it
/// is asked for, so it cannot disagree with the production it is made of.
/// </summary>
public class RegulatoryReader : DomainService
{
    /// <summary>The time in the tenant's zone.</summary>
    private TenantClock TenantClock => LazyServiceProvider.LazyGetRequiredService<TenantClock>();

    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<BatteryDailyProduction, Guid> _days;
    private readonly IRepository<MeterDailyVolume, Guid> _meterDays;
    private readonly IRepository<Meter, Guid> _meters;
    private readonly IRepository<Tank, Guid> _tanks;
    private readonly IRepository<StrapTable, Guid> _strapTables;
    private readonly IRepository<RunTicket, Guid> _tickets;
    private readonly IRepository<DirectEntry, Guid> _directs;
    private readonly IRepository<WellDailyAllocation, Guid> _allocations;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly IRepository<DispositionCode, Guid> _codes;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;

    public RegulatoryReader(
        IRepository<Battery, Guid> batteries, IRepository<BatteryDailyProduction, Guid> days, IRepository<MeterDailyVolume, Guid> meterDays,
        IRepository<Meter, Guid> meters, IRepository<Tank, Guid> tanks, IRepository<StrapTable, Guid> strapTables, IRepository<RunTicket, Guid> tickets,
        IRepository<DirectEntry, Guid> directs, IRepository<WellDailyAllocation, Guid> allocations, IRepository<ListItem, Guid> items,
        IRepository<DispositionCode, Guid> codes, IRepository<Completion, Guid> completions, IRepository<Well, Guid> wells, IRepository<Lease, Guid> leases)
    {
        _batteries = batteries;
        _days = days;
        _meterDays = meterDays;
        _meters = meters;
        _tanks = tanks;
        _strapTables = strapTables;
        _tickets = tickets;
        _directs = directs;
        _allocations = allocations;
        _items = items;
        _codes = codes;
        _completions = completions;
        _wells = wells;
        _leases = leases;
    }

    /// <param name="batteryIds">The batteries to read.</param>
    /// <param name="visibleCompletionIds">
    /// The completions the caller may see; null for all. The others are still worked out, so a visible
    /// line's share is of the whole battery, and then left out with the battery's "not allocated" line.
    /// </param>
    public async Task<RegulatoryMonth> ReadAsync(int year, int month, IReadOnlyCollection<Guid> batteryIds, IReadOnlySet<Guid>? visibleCompletionIds)
    {
        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var ids = batteryIds.ToList();

        var batteries = await _batteries.GetListAsync(x => ids.Contains(x.Id));
        var days = (await _days.GetListAsync(x => ids.Contains(x.BatteryId) && x.Date >= first && x.Date <= last)).ToLookup(x => x.BatteryId);
        var allocations = await _allocations.GetListAsync(x => ids.Contains(x.BatteryId) && x.Date >= first && x.Date <= last);
        var keys = await KeysAsync(allocations.Select(x => x.CompletionId).Distinct().ToList());
        var wellDays = allocations
            .Select(x => (x.BatteryId, Day: new RegulatoryWellDay(
                x.Date, keys.GetValueOrDefault(x.CompletionId), x.CompletionId, x.Oil ?? 0, x.Gas ?? 0, x.OilShare, x.GasShare,
                visibleCompletionIds != null && !visibleCompletionIds.Contains(x.CompletionId))))
            .ToLookup(x => x.BatteryId, x => x.Day);

        var uncoded = new List<UncodedVolume>();
        var dispositions = await DispositionsAsync(ids, first, last, uncoded);

        var today = TenantClock.Today;
        var result = new List<RegulatoryBatteryMonth>();
        var notClosed = new List<(Guid, DateOnly)>();
        var notAllocated = new List<(Guid, DateOnly)>();
        foreach (var battery in batteries.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
        {
            var stored = days[battery.Id].OrderBy(x => x.Date).ToList();
            var gone = dispositions[battery.Id].ToLookup(x => x.Date, x => x.Disposition);
            var batteryDays = stored.Select(x => x.Date).Union(gone.Select(x => x.Key)).OrderBy(x => x)
                .Select(date =>
                {
                    var day = stored.FirstOrDefault(x => x.Date == date);
                    return new RegulatoryBatteryDay(date, day?.OilStock ?? 0, day?.OilPreviousStock ?? 0, gone[date].ToList());
                })
                .ToList();
            var ofBattery = wellDays[battery.Id].ToList();

            var lines = RegulatoryRules.Lines(await OpeningAsync(battery.Id, first, stored), batteryDays, ofBattery);
            var partial = ofBattery.Any(x => x.Hidden);
            result.Add(new RegulatoryBatteryMonth(
                battery.Id, lines.Where(x => x.Kind != LineKind.Hidden && (!partial || x.Kind != LineKind.NotAllocated)).ToList(), partial));

            // A battery that had nothing in the month has no days to close.
            if (batteryDays.Count > 0 || ofBattery.Count > 0)
            {
                var open = battery.ClosedThrough == null || battery.ClosedThrough < first ? first : battery.ClosedThrough.Value.AddDays(1);
                for (var date = open; date <= last && date <= today; date = date.AddDays(1))
                {
                    notClosed.Add((battery.Id, date));
                }
            }

            var shares = ofBattery.ToLookup(x => x.Date);
            notAllocated.AddRange(batteryDays
                .Where(day =>
                    ((day.OilStock != day.OilPreviousStock || day.Dispositions.Any(d => d.IsOil && d.Volume != 0)) && shares[day.Date].Sum(x => x.OilShare ?? 0) == 0)
                    || (day.Dispositions.Any(d => !d.IsOil && d.Volume != 0) && shares[day.Date].Sum(x => x.GasShare ?? 0) == 0))
                .Select(day => (battery.Id, day.Date)));
        }

        return new RegulatoryMonth(first, last, result, notClosed, notAllocated, uncoded);
    }

    /// <summary>
    /// The oil the battery held when the month began: what its first day of the month started from, or,
    /// when the month has no day, what its last day before it ended with.
    /// </summary>
    private async Task<decimal> OpeningAsync(Guid batteryId, DateOnly first, IReadOnlyList<BatteryDailyProduction> stored)
    {
        if (stored.Count > 0)
        {
            return stored[0].OilPreviousStock;
        }

        var query = (await _days.GetQueryableAsync()).Where(x => x.BatteryId == batteryId && x.Date < first).OrderByDescending(x => x.Date);
        return (await AsyncExecuter.FirstOrDefaultAsync(query))?.OilStock ?? 0;
    }

    /// <summary>Each completion's regulatory ID: its own, else its well's, else its lease's.</summary>
    private async Task<Dictionary<Guid, string?>> KeysAsync(List<Guid> completionIds)
    {
        var completions = await _completions.GetListAsync(x => completionIds.Contains(x.Id));
        var wellIds = completions.Select(x => x.WellId).Distinct().ToList();
        var wells = (await _wells.GetListAsync(x => wellIds.Contains(x.Id))).ToDictionary(x => x.Id);
        var leaseIds = wells.Values.Select(x => x.LeaseId).Distinct().ToList();
        var leases = (await _leases.GetListAsync(x => leaseIds.Contains(x.Id))).ToDictionary(x => x.Id);
        return completions.ToDictionary(x => x.Id, x =>
        {
            var well = wells.GetValueOrDefault(x.WellId);
            var lease = well == null ? null : leases.GetValueOrDefault(well.LeaseId);
            return RegulatoryRules.Key(x.RegulatoryId, well?.RegulatoryId, lease?.RegulatoryId);
        });
    }

    /// <summary>
    /// Where each battery day's oil and gas went, under the code of what it was entered as: a meter's
    /// type, a ticket's disposition, or the code that takes direct entry. The same meters and tickets
    /// count, and the same way, as when the battery's day was worked out.
    /// </summary>
    private async Task<ILookup<Guid, (DateOnly Date, DayDisposition Disposition)>> DispositionsAsync(
        List<Guid> ids, DateOnly first, DateOnly last, List<UncodedVolume> uncoded)
    {
        var codes = await _codes.GetListAsync();
        var items = (await _items.GetListAsync(x => x.Kind == ListKind.MeterType || x.Kind == ListKind.RunTicketDisposition)).ToDictionary(x => x.Id);
        var directOil = codes.FirstOrDefault(x => x.Product == DispositionProduct.Oil && x.TakesDirectEntry)?.Id;
        var directGas = codes.FirstOrDefault(x => x.Product == DispositionProduct.Gas && x.TakesDirectEntry)?.Id;
        var found = new List<(Guid BatteryId, DateOnly Date, DayDisposition Disposition)>();
        var loose = new Dictionary<(Guid BatteryId, bool IsOil, DispositionSource Source, NoCodeReason Reason, string Label), decimal>();

        void Add(Guid batteryId, DateOnly date, bool isOil, Guid? codeId, DispositionSource source, decimal volume, NoCodeReason reason, string label)
        {
            if (volume == 0)
            {
                return;
            }

            found.Add((batteryId, date, new DayDisposition(isOil, codeId, source, volume)));
            if (codeId == null)
            {
                var key = (batteryId, isOil, source, reason, label);
                loose[key] = loose.GetValueOrDefault(key) + volume;
            }
        }

        var meters = (await _meters.GetListAsync(x => ids.Contains(x.BatteryId))).ToDictionary(x => x.Id);
        foreach (var day in await _meterDays.GetListAsync(x => ids.Contains(x.BatteryId) && x.Date >= first && x.Date <= last))
        {
            if (!meters.TryGetValue(day.MeterId, out var meter) || meter.Counts == MeterCounts.NotCounted
                || meter.Product is not (MeterProduct.Oil or MeterProduct.Gas))
            {
                continue;
            }

            var isOil = meter.Product == MeterProduct.Oil;
            var type = meter.MeterTypeId == null ? null : items.GetValueOrDefault(meter.MeterTypeId.Value);
            Add(
                meter.BatteryId, day.Date, isOil, isOil ? type?.OilDispositionCodeId : type?.GasDispositionCodeId, DispositionSource.Meter,
                meter.Counts == MeterCounts.Deducted ? -day.Volume : day.Volume,
                type == null ? NoCodeReason.MeterHasNoType : NoCodeReason.TypeHasNoCode, type?.Name ?? meter.Name);
        }

        var tickets = await _tickets.GetListAsync(x => ids.Contains(x.BatteryId) && x.Date >= first && x.Date <= last);
        if (tickets.Count > 0)
        {
            var tankIds = tickets.Select(x => x.TankId).Distinct().ToList();
            var tanks = (await _tanks.GetListAsync(x => tankIds.Contains(x.Id))).ToDictionary(x => x.Id);
            var tables = await _strapTables.GetListAsync(x => tankIds.Contains(x.TankId), includeDetails: true);
            foreach (var ticket in tickets)
            {
                if (!tanks.TryGetValue(ticket.TankId, out var tank) || tank.Product != TankProduct.Oil)
                {
                    continue;
                }

                var disposition = ticket.DispositionId == null ? null : items.GetValueOrDefault(ticket.DispositionId.Value);
                Add(
                    ticket.BatteryId, ticket.Date, true, disposition?.OilDispositionCodeId, DispositionSource.Ticket,
                    GaugingRules.TicketBarrels(ticket, tank, tables),
                    disposition == null ? NoCodeReason.TicketHasNoDisposition : NoCodeReason.DispositionHasNoCode,
                    disposition?.Name ?? "Run tickets with no disposition");
            }
        }

        foreach (var direct in await _directs.GetListAsync(x => ids.Contains(x.BatteryId) && x.Date >= first && x.Date <= last))
        {
            Add(direct.BatteryId, direct.Date, true, directOil, DispositionSource.DirectEntry, direct.Oil, NoCodeReason.NoCodeTakesDirectEntry, "Direct entry");
            Add(direct.BatteryId, direct.Date, false, directGas, DispositionSource.DirectEntry, direct.Gas, NoCodeReason.NoCodeTakesDirectEntry, "Direct entry");
        }

        uncoded.AddRange(loose.Select(x => new UncodedVolume(x.Key.BatteryId, x.Key.IsOil, x.Key.Source, x.Key.Reason, x.Key.Label, x.Value)));
        return found.ToLookup(x => x.BatteryId, x => (x.Date, x.Disposition));
    }
}
