using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Production;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>
/// Owns the stored daily volumes. Whoever saves an entry tells it which tank, meter or battery day
/// changed, and it recalculates the days that depend on it, in the same unit of work. A rebuild from
/// the entries gives the same rows, which <see cref="MatchesRebuildAsync"/> checks.
///
/// A closed day is changed only when an entry of that day is itself changed. A change to a tank's
/// factor or strap table, and a rebuild, leave closed days as they stand.
/// </summary>
public class GaugingCalculator : DomainService
{
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<Tank, Guid> _tanks;
    private readonly IRepository<Meter, Guid> _meters;
    private readonly IRepository<StrapTable, Guid> _strapTables;
    private readonly IRepository<TankGauge, Guid> _gauges;
    private readonly IRepository<MeterReading, Guid> _readings;
    private readonly IRepository<RunTicket, Guid> _tickets;
    private readonly IRepository<DirectEntry, Guid> _directs;
    private readonly IRepository<TankDailyVolume, Guid> _tankVolumes;
    private readonly IRepository<MeterDailyVolume, Guid> _meterVolumes;
    private readonly IRepository<BatteryDailyProduction, Guid> _production;
    private readonly AllocationCalculator _allocations;

    public GaugingCalculator(
        IRepository<Battery, Guid> batteries,
        IRepository<Tank, Guid> tanks,
        IRepository<Meter, Guid> meters,
        IRepository<StrapTable, Guid> strapTables,
        IRepository<TankGauge, Guid> gauges,
        IRepository<MeterReading, Guid> readings,
        IRepository<RunTicket, Guid> tickets,
        IRepository<DirectEntry, Guid> directs,
        IRepository<TankDailyVolume, Guid> tankVolumes,
        IRepository<MeterDailyVolume, Guid> meterVolumes,
        IRepository<BatteryDailyProduction, Guid> production,
        AllocationCalculator allocations)
    {
        _batteries = batteries;
        _tanks = tanks;
        _meters = meters;
        _strapTables = strapTables;
        _gauges = gauges;
        _readings = readings;
        _tickets = tickets;
        _directs = directs;
        _tankVolumes = tankVolumes;
        _meterVolumes = meterVolumes;
        _production = production;
        _allocations = allocations;
    }

    /// <summary>
    /// A gauge of the tank was added, changed or removed on the date. Recalculates the tank from the day
    /// after the gauge before it through the next gauge after it, and the battery for those days. The next
    /// gauged day is the last whose "yesterday" can have moved: what the tank held on it has not changed.
    /// </summary>
    public async Task TankChangedAsync(Guid tankId, DateOnly date)
    {
        var tank = await _tanks.GetAsync(tankId);
        var query = await _gauges.GetQueryableAsync();
        var before = await AsyncExecuter.FirstOrDefaultAsync(
            query.Where(x => x.TankId == tankId && x.Date < date).OrderByDescending(x => x.Date));
        var onTheDay = await AsyncExecuter.FirstOrDefaultAsync(query.Where(x => x.TankId == tankId && x.Date == date));
        var after = await AsyncExecuter.FirstOrDefaultAsync(
            query.Where(x => x.TankId == tankId && x.Date > date).OrderBy(x => x.Date));

        var start = before?.Date.AddDays(1) ?? date;
        var end = after?.Date ?? date;
        var gauges = new[] { before, onTheDay, after }.Where(x => x != null).Select(x => x!).ToList();
        var tables = await _strapTables.GetListAsync(x => x.TankId == tankId, includeDetails: true);
        var desired = GaugingRules.TankDays(tank, gauges, tables, includeFirst: before == null).ToList();
        var existing = await _tankVolumes.GetListAsync(x => x.TankId == tankId && x.Date >= start && x.Date <= end);
        await SyncTanksAsync(tank.BatteryId, existing, desired, false);
        await ProductionAsync(await _batteries.GetAsync(tank.BatteryId), start, end, null, null, false);
    }

    /// <summary>A reading of the meter was added, changed or removed on the date.</summary>
    public async Task MeterChangedAsync(Guid meterId, DateOnly date)
    {
        var meter = await _meters.GetAsync(meterId);
        var query = await _readings.GetQueryableAsync();
        var before = await AsyncExecuter.FirstOrDefaultAsync(
            query.Where(x => x.MeterId == meterId && x.Date < date).OrderByDescending(x => x.Date));
        var onTheDay = await AsyncExecuter.FirstOrDefaultAsync(query.Where(x => x.MeterId == meterId && x.Date == date));
        var after = await AsyncExecuter.FirstOrDefaultAsync(
            query.Where(x => x.MeterId == meterId && x.Date > date).OrderBy(x => x.Date));

        var start = before?.Date.AddDays(1) ?? date;
        var end = after?.Date ?? date;
        var readings = new[] { before, onTheDay, after }.Where(x => x != null).Select(x => x!).ToList();
        var desired = GaugingRules.MeterDays(meterId, readings, includeFirst: before == null).ToList();
        var existing = await _meterVolumes.GetListAsync(x => x.MeterId == meterId && x.Date >= start && x.Date <= end);
        await SyncMetersAsync(meter.BatteryId, existing, desired, false);
        await ProductionAsync(await _batteries.GetAsync(meter.BatteryId), start, end, null, null, false);
    }

    /// <summary>A run ticket or the direct entry of the battery changed on the date.</summary>
    public async Task BatteryDayChangedAsync(Guid batteryId, DateOnly date)
    {
        await ProductionAsync(await _batteries.GetAsync(batteryId), date, date, null, null, false);
    }

    /// <summary>
    /// What turns the tank's gauges into barrels changed (its factor, whether it uses strap tables, a strap
    /// table, or what it holds). Recalculates the tank and its battery from the date, or from the start,
    /// leaving closed days alone.
    /// </summary>
    public async Task TankTableChangedAsync(Guid tankId, DateOnly? from)
    {
        var tank = await _tanks.GetAsync(tankId);
        var battery = await _batteries.GetAsync(tank.BatteryId);
        var start = Later(from ?? DateOnly.MinValue, FirstOpenDay(battery));
        var tables = await _strapTables.GetListAsync(x => x.TankId == tankId, includeDetails: true);
        var gauges = (await _gauges.GetListAsync(x => x.TankId == tankId)).OrderBy(x => x.Date).ToList();
        var desired = GaugingRules.TankDays(tank, gauges, tables).Where(x => x.Date >= start).ToList();
        var existing = await _tankVolumes.GetListAsync(x => x.TankId == tankId && x.Date >= start);
        await SyncTanksAsync(battery.Id, existing, desired, false);
        await ProductionAsync(battery, start, DateOnly.MaxValue, null, null, false);
    }

    /// <summary>
    /// What a meter measures, or whether it counts, changed. Its volumes stand; the battery's days are
    /// recalculated, leaving closed days alone.
    /// </summary>
    public async Task MeterSettingsChangedAsync(Guid meterId)
    {
        var meter = await _meters.GetAsync(meterId);
        var battery = await _batteries.GetAsync(meter.BatteryId);
        await ProductionAsync(battery, FirstOpenDay(battery), DateOnly.MaxValue, null, null, false);
    }

    /// <summary>
    /// Works out every stored volume of the battery again from its entries, leaving closed days alone.
    /// Answers how many stored rows had to be added, changed or removed: none, when all was well.
    /// </summary>
    public Task<int> RebuildBatteryAsync(Guid batteryId) => RebuildAsync(batteryId, false);

    /// <summary>True when a rebuild would change nothing: the stored volumes are what the entries give.</summary>
    public async Task<bool> MatchesRebuildAsync(Guid batteryId) => await RebuildAsync(batteryId, true) == 0;

    private async Task<int> RebuildAsync(Guid batteryId, bool dryRun)
    {
        var battery = await _batteries.GetAsync(batteryId);
        var open = FirstOpenDay(battery);
        var differences = 0;

        var tanks = await _tanks.GetListAsync(x => x.BatteryId == batteryId);
        var tankIds = tanks.Select(x => x.Id).ToList();
        var tables = await _strapTables.GetListAsync(x => tankIds.Contains(x.TankId), includeDetails: true);
        var gauges = (await _gauges.GetListAsync(x => x.BatteryId == batteryId)).ToLookup(x => x.TankId);
        var storedTankDays = await _tankVolumes.GetListAsync(x => x.BatteryId == batteryId);
        var tankDays = tanks
            .SelectMany(tank => GaugingRules.TankDays(
                tank, gauges[tank.Id].OrderBy(x => x.Date).ToList(), tables.Where(x => x.TankId == tank.Id).ToList()))
            .Where(x => x.Date >= open)
            .ToList();
        differences += await SyncTanksAsync(batteryId, storedTankDays.Where(x => x.Date >= open).ToList(), tankDays, dryRun);

        var meters = await _meters.GetListAsync(x => x.BatteryId == batteryId);
        var readings = (await _readings.GetListAsync(x => x.BatteryId == batteryId)).ToLookup(x => x.MeterId);
        var storedMeterDays = await _meterVolumes.GetListAsync(x => x.BatteryId == batteryId);
        var meterDays = meters
            .SelectMany(meter => GaugingRules.MeterDays(meter.Id, readings[meter.Id].OrderBy(x => x.Date).ToList()))
            .Where(x => x.Date >= open)
            .ToList();
        differences += await SyncMetersAsync(batteryId, storedMeterDays.Where(x => x.Date >= open).ToList(), meterDays, dryRun);

        // The first open day still starts from the stock the last closed day ended with, as stored.
        var closedTankDays = storedTankDays.Where(x => x.Date < open).Select(x => x.ToDay());
        differences += await ProductionAsync(
            battery, open, DateOnly.MaxValue, tankDays.Concat(closedTankDays).ToList(), meterDays, dryRun);
        return differences;
    }

    /// <summary>
    /// Works out the battery's production for every day in the range that has anything entered or estimated,
    /// and makes the stored rows match. Tank and meter days are read from what is stored unless given.
    /// </summary>
    private async Task<int> ProductionAsync(
        Battery battery, DateOnly from, DateOnly to, IReadOnlyCollection<TankDay>? tankDays,
        IReadOnlyCollection<MeterDay>? meterDays, bool dryRun)
    {
        var id = battery.Id;
        var stockFrom = from == DateOnly.MinValue ? from : from.AddDays(-1);
        var tanks = await _tanks.GetListAsync(x => x.BatteryId == id);
        var tankIds = tanks.Select(x => x.Id).ToList();
        tankDays ??= (await _tankVolumes.GetListAsync(x => x.BatteryId == id && x.Date >= stockFrom && x.Date <= to))
            .Select(x => x.ToDay()).ToList();
        meterDays ??= (await _meterVolumes.GetListAsync(x => x.BatteryId == id && x.Date >= from && x.Date <= to))
            .Select(x => x.ToDay()).ToList();

        var inputs = new GaugingRules.BatteryInputs
        {
            Tanks = tanks.ToDictionary(x => x.Id),
            Meters = (await _meters.GetListAsync(x => x.BatteryId == id)).ToDictionary(x => x.Id),
            StrapTables = await _strapTables.GetListAsync(x => tankIds.Contains(x.TankId), includeDetails: true),
            TankDays = tankDays.ToLookup(x => x.Date),
            MeterDays = meterDays.ToLookup(x => x.Date),
            Tickets = (await _tickets.GetListAsync(x => x.BatteryId == id && x.Date >= from && x.Date <= to)).ToLookup(x => x.Date),
            Directs = (await _directs.GetListAsync(x => x.BatteryId == id && x.Date >= from && x.Date <= to)).ToDictionary(x => x.Date)
        };

        var desired = inputs.Dates()
            .Where(x => x >= from && x <= to)
            .Select(x => GaugingRules.BatteryDay(x, inputs))
            .Where(x => x != null)
            .Select(x => x!)
            .ToList();
        var existing = await _production.GetListAsync(x => x.BatteryId == id && x.Date >= from && x.Date <= to);
        var differences = await SyncAsync(
            _production, existing, desired, x => x.Date, x => x.Date, x => x.ToDay(), (row, day) => row.Set(day),
            day => new BatteryDailyProduction(GuidGenerator.Create(), id, day, CurrentTenant.Id), dryRun);
        if (!dryRun)
        {
            // What the battery made is what its wells share: the allocations of these days follow in the same save.
            await _allocations.ProductionChangedAsync(id, from, to);
        }

        return differences;
    }

    private Task<int> SyncTanksAsync(Guid batteryId, List<TankDailyVolume> existing, List<TankDay> desired, bool dryRun) =>
        SyncAsync(
            _tankVolumes, existing, desired, x => (x.TankId, x.Date), x => (x.TankId, x.Date), x => x.ToDay(),
            (row, day) => row.Set(day), day => new TankDailyVolume(GuidGenerator.Create(), batteryId, day, CurrentTenant.Id), dryRun);

    private Task<int> SyncMetersAsync(Guid batteryId, List<MeterDailyVolume> existing, List<MeterDay> desired, bool dryRun) =>
        SyncAsync(
            _meterVolumes, existing, desired, x => (x.MeterId, x.Date), x => (x.MeterId, x.Date), x => x.ToDay(),
            (row, day) => row.Set(day), day => new MeterDailyVolume(GuidGenerator.Create(), batteryId, day, CurrentTenant.Id), dryRun);

    /// <summary>
    /// Makes the stored rows equal the wanted values: changes the rows that differ, adds the missing and
    /// removes the rest. Answers how many rows differed; with <paramref name="dryRun"/> it only counts.
    /// </summary>
    private static async Task<int> SyncAsync<TRow, TValue, TKey>(
        IRepository<TRow, Guid> repository, List<TRow> existing, List<TValue> desired,
        Func<TRow, TKey> keyOfRow, Func<TValue, TKey> keyOfValue, Func<TRow, TValue> valueOfRow,
        Action<TRow, TValue> set, Func<TValue, TRow> create, bool dryRun)
        where TRow : class, IEntity<Guid>
        where TValue : notnull
        where TKey : notnull
    {
        var rows = existing.ToDictionary(keyOfRow);
        var changed = new List<TRow>();
        var added = new List<TRow>();
        foreach (var value in desired)
        {
            if (!rows.Remove(keyOfValue(value), out var row))
            {
                added.Add(create(value));
            }
            else if (!valueOfRow(row).Equals(value))
            {
                changed.Add(row);
                if (!dryRun)
                {
                    // Only now: these rows are tracked, and a dry run must leave them as they are.
                    set(row, value);
                }
            }
        }

        var differences = changed.Count + added.Count + rows.Count;
        if (dryRun || differences == 0)
        {
            return differences;
        }

        // Removals are saved first so a row may be re-added under the same tank and day.
        if (rows.Count > 0)
        {
            await repository.DeleteManyAsync(rows.Values, autoSave: true);
        }

        if (changed.Count > 0)
        {
            await repository.UpdateManyAsync(changed, autoSave: true);
        }

        if (added.Count > 0)
        {
            await repository.InsertManyAsync(added, autoSave: true);
        }

        return differences;
    }

    private static DateOnly FirstOpenDay(Battery battery) =>
        battery.ClosedThrough == null ? DateOnly.MinValue : battery.ClosedThrough.Value.AddDays(1);

    private static DateOnly Later(DateOnly a, DateOnly b) => a > b ? a : b;
}
