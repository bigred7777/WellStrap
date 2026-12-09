using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Uow;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Writes a demo gauging plan onto the current tenant's demo batteries, through the same rules real
/// entries go through, and then works out their daily volumes. Batteries are found by name; one the
/// tenant has since removed or renamed is skipped. Wells and their detail are not touched.
/// </summary>
public class DemoGaugingLoader : DomainService
{
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<CompletionStatus, Guid> _statuses;
    private readonly IRepository<CompletionClass, Guid> _classes;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly IRepository<Tank, Guid> _tanks;
    private readonly IRepository<Meter, Guid> _meters;
    private readonly IRepository<DirectEntry, Guid> _directs;
    private readonly EquipmentManager _equipment;
    private readonly EntryManager _entries;
    private readonly GaugingCalculator _calculator;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ILoadSession _session;

    public DemoGaugingLoader(
        IRepository<Battery, Guid> batteries,
        IRepository<Completion, Guid> completions,
        IRepository<CompletionStatus, Guid> statuses,
        IRepository<CompletionClass, Guid> classes,
        IRepository<ListItem, Guid> items,
        IRepository<Tank, Guid> tanks,
        IRepository<Meter, Guid> meters,
        IRepository<DirectEntry, Guid> directs,
        EquipmentManager equipment,
        EntryManager entries,
        GaugingCalculator calculator,
        IUnitOfWorkManager unitOfWorkManager,
        ILoadSession session)
    {
        _batteries = batteries;
        _completions = completions;
        _statuses = statuses;
        _classes = classes;
        _items = items;
        _tanks = tanks;
        _meters = meters;
        _directs = directs;
        _equipment = equipment;
        _entries = entries;
        _calculator = calculator;
        _unitOfWorkManager = unitOfWorkManager;
        _session = session;
    }

    /// <summary>The tenant's batteries that came from the demo data: those that still carry a demo battery's name.</summary>
    public async Task<List<Battery>> GetDemoBatteriesAsync()
    {
        var names = DemoDataPlanBuilder.BatteryNames.ToList();
        return (await _batteries.GetListAsync(x => names.Contains(x.Name))).OrderBy(x => names.IndexOf(x.Name)).ToList();
    }

    /// <summary>True when any of these batteries already has a tank, a meter or a direct entry.</summary>
    public async Task<bool> AnyGaugingAsync(IReadOnlyCollection<Battery> batteries)
    {
        var ids = batteries.Select(x => x.Id).ToList();
        return await _tanks.AnyAsync(x => ids.Contains(x.BatteryId))
               || await _meters.AnyAsync(x => ids.Contains(x.BatteryId))
               || await _directs.AnyAsync(x => ids.Contains(x.BatteryId));
    }

    /// <summary>
    /// The demo batteries as they stand now, each with the number of producing oil and gas completions
    /// that currently flow to it. The plan sizes each battery's production from these.
    /// </summary>
    public async Task<List<DemoBatteryInfo>> ReadBatteriesAsync()
    {
        var batteries = await GetDemoBatteriesAsync();
        var current = await CurrentAssignmentsAsync();
        var producing = (await _statuses.GetListAsync(x => x.IsProducing)).Select(x => x.Id).ToHashSet();
        var classes = (await _classes.GetListAsync()).ToDictionary(x => x.Id, x => x.Code);

        int Count(Guid batteryId, string classCode) => current.Count(x =>
            x.BatteryId == batteryId && producing.Contains(x.StatusId) && x.ClassId != null
            && classes.GetValueOrDefault(x.ClassId.Value) == classCode);

        return batteries.Select(x => new DemoBatteryInfo(x.Name, Count(x.Id, "OIL"), Count(x.Id, "GAS"))).ToList();
    }

    private async Task<List<CompletionAssignment>> CurrentAssignmentsAsync()
    {
        return (await _completions.GetListAsync(includeDetails: true))
            .Select(x => x.Assignments.OrderByDescending(a => a.EffectiveDate).FirstOrDefault())
            .Where(x => x != null)
            .Select(x => x!)
            .ToList();
    }

    public async Task LoadAsync(DemoGaugingPlan plan)
    {
        var tenantId = CurrentTenant.Id;
        var batteryIds = (await GetDemoBatteriesAsync()).ToDictionary(x => x.Name, x => x.Id);

        // A battery is gauged on the route most of its wells are on.
        var routes = (await CurrentAssignmentsAsync())
            .Where(x => x.BatteryId != null && x.RouteId != null)
            .GroupBy(x => x.BatteryId!.Value)
            .ToDictionary(x => x.Key, x => x.GroupBy(a => a.RouteId!.Value).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key);

        var meterTypes = await ItemsAsync(ListKind.MeterType, plan.MeterTypes, tenantId);
        var haulers = await ItemsAsync(ListKind.PurchaserTransporter, plan.Haulers, tenantId);
        var dispositions = await ItemsAsync(
            ListKind.RunTicketDisposition, plan.Batteries.SelectMany(x => x.Tanks).SelectMany(x => x.Tickets).Select(x => x.Disposition).Distinct(),
            tenantId);
        await _session.SaveAndReleaseAsync();

        foreach (var planned in plan.Batteries)
        {
            if (!batteryIds.TryGetValue(planned.Name, out var batteryId))
            {
                continue;
            }

            var battery = await _batteries.GetAsync(batteryId);
            if (battery.RouteId == null && routes.TryGetValue(batteryId, out var routeId))
            {
                battery.RouteId = routeId;
            }

            var order = 0;
            foreach (var plannedTank in planned.Tanks)
            {
                order += 10;
                var tank = await _equipment.AddTankAsync(battery, new TankValues(
                    plannedTank.Name, plannedTank.Product, plannedTank.BarrelsPerInch, plannedTank.Capacity,
                    UsesStrapTable: plannedTank.StrapTables.Count > 0, SortOrder: order));
                foreach (var table in plannedTank.StrapTables)
                {
                    await _equipment.SetStrapTableAsync(tank, table.EffectiveDate, table.Rows);
                }

                foreach (var gauge in plannedTank.Gauges)
                {
                    await _entries.SetGaugeAsync(battery, tank, gauge.Date, new GaugeValues(gauge.Height, gauge.WaterInOil), true, autoSave: false);
                }

                foreach (var ticket in plannedTank.Tickets)
                {
                    await _entries.SetTicketAsync(
                        battery, tank, ticket.Date, null,
                        new TicketValues(
                            ticket.Number, ticket.OpeningHeight, ticket.ClosingHeight, ticket.Barrels, dispositions[ticket.Disposition],
                            haulers[ticket.Hauler], ticket.BsAndW, ticket.Gravity, ticket.Temperature),
                        true, autoSave: false);
                }
            }

            order = 0;
            foreach (var plannedMeter in planned.Meters)
            {
                order += 10;
                var meter = await _equipment.AddMeterAsync(battery, new MeterValues(
                    plannedMeter.Name, plannedMeter.Product, plannedMeter.Counts, meterTypes[plannedMeter.Type], SortOrder: order));
                foreach (var reading in plannedMeter.Readings)
                {
                    await _entries.SetReadingAsync(
                        battery, meter, reading.Date, new ReadingValues(reading.Reading, reading.Adjustment, reading.Comments), true, autoSave: false);
                }
            }

            foreach (var direct in planned.Directs)
            {
                await _entries.SetDirectAsync(battery, direct.Date, new DirectValues(direct.Oil, direct.Water, direct.Gas), true, autoSave: false);
            }

            // Everything of the battery is saved together, worked out, and only then closed: closing
            // first would leave the closed days without their volumes.
            await _unitOfWorkManager.Current!.SaveChangesAsync();
            await _calculator.RebuildBatteryAsync(batteryId);
            battery.ClosedThrough = planned.ClosedThrough;
            await _batteries.UpdateAsync(battery);
            await _session.SaveAndReleaseAsync();
        }
    }

    /// <summary>The ids of the named entries of a list, adding those the tenant does not have.</summary>
    private async Task<Dictionary<string, Guid>> ItemsAsync(ListKind kind, IEnumerable<string> names, Guid? tenantId)
    {
        var existing = (await _items.GetListAsync(x => x.Kind == kind))
            .GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.First().Id, StringComparer.OrdinalIgnoreCase);
        var order = existing.Count * 10;
        foreach (var name in names.Where(x => !existing.ContainsKey(x)).ToList())
        {
            order += 10;
            var item = new ListItem(GuidGenerator.Create(), kind, name, tenantId) { SortOrder = order };
            await _items.InsertAsync(item);
            existing[name] = item.Id;
        }

        return existing;
    }
}
