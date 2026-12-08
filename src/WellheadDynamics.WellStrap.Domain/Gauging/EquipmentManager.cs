using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>Adds, changes and removes the tanks, strap tables and meters of a battery, keeping their rules.</summary>
public class EquipmentManager : DomainService
{
    private readonly IRepository<Tank, Guid> _tanks;
    private readonly IRepository<StrapTable, Guid> _strapTables;
    private readonly IRepository<Meter, Guid> _meters;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly IRepository<TankGauge, Guid> _gauges;
    private readonly IRepository<RunTicket, Guid> _tickets;
    private readonly IRepository<MeterReading, Guid> _readings;

    public EquipmentManager(
        IRepository<Tank, Guid> tanks,
        IRepository<StrapTable, Guid> strapTables,
        IRepository<Meter, Guid> meters,
        IRepository<ListItem, Guid> items,
        IRepository<TankGauge, Guid> gauges,
        IRepository<RunTicket, Guid> tickets,
        IRepository<MeterReading, Guid> readings)
    {
        _gauges = gauges;
        _tickets = tickets;
        _readings = readings;
        _tanks = tanks;
        _strapTables = strapTables;
        _meters = meters;
        _items = items;
    }

    // Tanks

    public async Task<Tank> AddTankAsync(Battery battery, TankValues values)
    {
        await CheckTankNameAsync(battery.Id, values.Name, null);
        var tank = new Tank(GuidGenerator.Create(), battery.Id, values, CurrentTenant.Id);
        return await _tanks.InsertAsync(tank, autoSave: true);
    }

    public async Task ChangeTankAsync(Tank tank, TankValues values)
    {
        await CheckTankNameAsync(tank.BatteryId, values.Name, tank.Id);
        tank.Apply(values);
        await _tanks.UpdateAsync(tank, autoSave: true);
    }

    /// <summary>Refused once the tank has a gauge or a run ticket; it is made inactive instead.</summary>
    public async Task RemoveTankAsync(Tank tank)
    {
        if (await _gauges.AnyAsync(x => x.TankId == tank.Id) || await _tickets.AnyAsync(x => x.TankId == tank.Id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.TankHasEntries);
        }

        await _strapTables.DeleteAsync(x => x.TankId == tank.Id, autoSave: true);
        await _tanks.DeleteAsync(tank, autoSave: true);
    }

    private async Task CheckTankNameAsync(Guid batteryId, string name, Guid? exceptId)
    {
        var trimmed = (name ?? "").Trim();
        var names = (await _tanks.GetListAsync(x => x.BatteryId == batteryId && x.Id != exceptId)).Select(x => x.Name);
        if (names.Any(x => string.Equals(x, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.TankNameInUse).WithData("Name", trimmed);
        }
    }

    // Strap tables

    /// <summary>Saves the tank's table for a date, replacing the rows of one already in force from that date.</summary>
    public async Task<StrapTable> SetStrapTableAsync(Tank tank, DateOnly effectiveDate, IEnumerable<StrapRow> rows)
    {
        var all = await _strapTables.GetListAsync(x => x.TankId == tank.Id, includeDetails: true);
        var table = all.FirstOrDefault(x => x.EffectiveDate == effectiveDate);
        if (table == null)
        {
            table = new StrapTable(GuidGenerator.Create(), tank.Id, effectiveDate, CurrentTenant.Id);
            table.SetRows(rows, GuidGenerator.Create);
            return await _strapTables.InsertAsync(table, autoSave: true);
        }

        table.SetRows(rows, GuidGenerator.Create);
        return await _strapTables.UpdateAsync(table, autoSave: true);
    }

    public Task RemoveStrapTableAsync(StrapTable table) => _strapTables.DeleteAsync(table, autoSave: true);

    // Meters

    public async Task<Meter> AddMeterAsync(Battery battery, MeterValues values)
    {
        await CheckMeterAsync(battery.Id, values, null);
        var meter = new Meter(GuidGenerator.Create(), battery.Id, values, CurrentTenant.Id);
        return await _meters.InsertAsync(meter, autoSave: true);
    }

    public async Task ChangeMeterAsync(Meter meter, MeterValues values)
    {
        await CheckMeterAsync(meter.BatteryId, values, meter);
        meter.Apply(values);
        await _meters.UpdateAsync(meter, autoSave: true);
    }

    /// <summary>Refused once the meter has a reading; it is made inactive instead.</summary>
    public async Task RemoveMeterAsync(Meter meter)
    {
        if (await _readings.AnyAsync(x => x.MeterId == meter.Id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.MeterHasEntries);
        }

        await _meters.DeleteAsync(meter, autoSave: true);
    }

    private async Task CheckMeterAsync(Guid batteryId, MeterValues values, Meter? before)
    {
        var trimmed = (values.Name ?? "").Trim();
        var exceptId = before?.Id;
        var names = (await _meters.GetListAsync(x => x.BatteryId == batteryId && x.Id != exceptId)).Select(x => x.Name);
        if (names.Any(x => string.Equals(x, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.MeterNameInUse).WithData("Name", trimmed);
        }

        await CheckItemAsync(values.MeterTypeId, ListKind.MeterType, "meter type", before?.MeterTypeId);
    }

    /// <summary>A list entry must exist, be of the right list, and be active unless it was already the value.</summary>
    public async Task CheckItemAsync(Guid? id, ListKind kind, string field, Guid? before)
    {
        if (id == null)
        {
            return;
        }

        var item = await _items.FindAsync(id.Value);
        if (item == null || item.Kind != kind)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.UnknownReference).WithData("Field", field);
        }

        if (!item.IsActive && id != before)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.InactiveReference).WithData("Field", field);
        }
    }
}
