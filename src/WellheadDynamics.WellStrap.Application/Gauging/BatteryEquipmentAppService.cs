using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Gauging;

[Authorize(WellStrapPermissions.Wells.Default)]
public class BatteryEquipmentAppService : WellStrapAppService, IBatteryEquipmentAppService
{
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<Operator, Guid> _operators;
    private readonly IRepository<Tank, Guid> _tanks;
    private readonly IRepository<StrapTable, Guid> _strapTables;
    private readonly IRepository<Meter, Guid> _meters;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly EquipmentManager _equipment;
    private readonly GaugingCalculator _calculator;

    public BatteryEquipmentAppService(
        IRepository<Battery, Guid> batteries,
        IRepository<Operator, Guid> operators,
        IRepository<Tank, Guid> tanks,
        IRepository<StrapTable, Guid> strapTables,
        IRepository<Meter, Guid> meters,
        IRepository<ListItem, Guid> items,
        EquipmentManager equipment,
        GaugingCalculator calculator)
    {
        _calculator = calculator;
        _batteries = batteries;
        _operators = operators;
        _tanks = tanks;
        _strapTables = strapTables;
        _meters = meters;
        _items = items;
        _equipment = equipment;
    }

    public async Task<BatteryEquipmentDto> GetAsync(Guid id)
    {
        return await MapAsync(await Scope.BatteryAsync(id));
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryEquipmentDto> CreateTankAsync(Guid id, SaveTankDto input)
    {
        var battery = await Scope.BatteryAsync(id);
        await _equipment.AddTankAsync(battery, Values(input));
        return await MapAsync(battery);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryEquipmentDto> UpdateTankAsync(Guid id, Guid tankId, SaveTankDto input)
    {
        var battery = await Scope.BatteryAsync(id);
        var tank = await GetTankAsync(battery, tankId);
        var before = (tank.BarrelsPerInch, tank.UsesStrapTable, tank.Product);
        await _equipment.ChangeTankAsync(tank, Values(input));
        if (before != (tank.BarrelsPerInch, tank.UsesStrapTable, tank.Product))
        {
            // What its gauges are worth changed: days that are not closed are worked out again.
            await _calculator.TankTableChangedAsync(tank.Id, null);
        }

        return await MapAsync(battery);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryEquipmentDto> DeleteTankAsync(Guid id, Guid tankId)
    {
        var battery = await Scope.BatteryAsync(id);
        await _equipment.RemoveTankAsync(await GetTankAsync(battery, tankId));
        return await MapAsync(battery);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryEquipmentDto> SaveStrapTableAsync(Guid id, Guid tankId, SaveStrapTableDto input)
    {
        var battery = await Scope.BatteryAsync(id);
        var tank = await GetTankAsync(battery, tankId);
        await _equipment.SetStrapTableAsync(
            tank, input.EffectiveDate, input.Rows.Select(x => new StrapRow(x.Height, x.Barrels, x.BarrelsPerInch)));
        await _calculator.TankTableChangedAsync(tank.Id, input.EffectiveDate);
        return await MapAsync(battery);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryEquipmentDto> DeleteStrapTableAsync(Guid id, Guid strapTableId)
    {
        var battery = await Scope.BatteryAsync(id);
        var table = await _strapTables.GetAsync(strapTableId);
        await GetTankAsync(battery, table.TankId);
        await _equipment.RemoveStrapTableAsync(table);
        await _calculator.TankTableChangedAsync(table.TankId, table.EffectiveDate);
        return await MapAsync(battery);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryEquipmentDto> CreateMeterAsync(Guid id, SaveMeterDto input)
    {
        var battery = await Scope.BatteryAsync(id);
        await _equipment.AddMeterAsync(battery, Values(input));
        return await MapAsync(battery);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryEquipmentDto> UpdateMeterAsync(Guid id, Guid meterId, SaveMeterDto input)
    {
        var battery = await Scope.BatteryAsync(id);
        var meter = await GetMeterAsync(battery, meterId);
        var before = (meter.Product, meter.Counts);
        await _equipment.ChangeMeterAsync(meter, Values(input));
        if (before != (meter.Product, meter.Counts))
        {
            await _calculator.MeterSettingsChangedAsync(meter.Id);
        }

        return await MapAsync(battery);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryEquipmentDto> DeleteMeterAsync(Guid id, Guid meterId)
    {
        var battery = await Scope.BatteryAsync(id);
        await _equipment.RemoveMeterAsync(await GetMeterAsync(battery, meterId));
        return await MapAsync(battery);
    }

    private async Task<Tank> GetTankAsync(Battery battery, Guid tankId)
    {
        var tank = await _tanks.GetAsync(tankId);
        return tank.BatteryId == battery.Id
            ? tank
            : throw new BusinessException(WellStrapDomainErrorCodes.Gauging.NotInThisBattery);
    }

    private async Task<Meter> GetMeterAsync(Battery battery, Guid meterId)
    {
        var meter = await _meters.GetAsync(meterId);
        return meter.BatteryId == battery.Id
            ? meter
            : throw new BusinessException(WellStrapDomainErrorCodes.Gauging.NotInThisBattery);
    }

    private static TankValues Values(SaveTankDto x) => new(
        x.Name, x.Product, x.BarrelsPerInch, x.NominalCapacity, x.UsesStrapTable, x.IsActive, x.SortOrder, x.Comments);

    private static MeterValues Values(SaveMeterDto x) => new(
        x.Name, x.Product, x.Counts, x.MeterTypeId, x.IsActive, x.SortOrder, x.Comments);

    private async Task<BatteryEquipmentDto> MapAsync(Battery battery)
    {
        var tanks = await _tanks.GetListAsync(x => x.BatteryId == battery.Id);
        var tankIds = tanks.Select(x => x.Id).ToList();
        var tables = await _strapTables.GetListAsync(x => tankIds.Contains(x.TankId), includeDetails: true);
        var meters = await _meters.GetListAsync(x => x.BatteryId == battery.Id);
        var itemIds = meters.Select(x => x.MeterTypeId).Append(battery.RouteId).Where(x => x != null).Distinct().ToList();
        var items = (await _items.GetListAsync(x => itemIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);

        return new BatteryEquipmentDto
        {
            Id = battery.Id,
            Name = battery.Name,
            OperatorId = battery.OperatorId,
            OperatorName = (await _operators.GetAsync(battery.OperatorId)).Name,
            RouteId = battery.RouteId,
            RouteName = battery.RouteId == null ? null : items.GetValueOrDefault(battery.RouteId.Value),
            IsActive = battery.IsActive,
            ClosedThrough = battery.ClosedThrough,
            Latitude = battery.Latitude,
            Longitude = battery.Longitude,
            ComminglePermit = battery.ComminglePermit,
            Comments = battery.Comments,
            Tanks = tanks.OrderBy(x => x.SortOrder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(x => new TankDto
            {
                Id = x.Id,
                Name = x.Name,
                Product = x.Product,
                NominalCapacity = x.NominalCapacity,
                BarrelsPerInch = x.BarrelsPerInch,
                UsesStrapTable = x.UsesStrapTable,
                IsActive = x.IsActive,
                SortOrder = x.SortOrder,
                Comments = x.Comments,
                StrapTables = tables.Where(t => t.TankId == x.Id).OrderBy(t => t.EffectiveDate).Select(t => new StrapTableDto
                {
                    Id = t.Id,
                    EffectiveDate = t.EffectiveDate,
                    Rows = t.ToRows().Select(r => new StrapRowDto
                    {
                        Height = r.Height, Barrels = r.Barrels, BarrelsPerInch = r.BarrelsPerInch
                    }).ToList()
                }).ToList()
            }).ToList(),
            Meters = meters.OrderBy(x => x.SortOrder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(x => new MeterDto
            {
                Id = x.Id,
                Name = x.Name,
                Product = x.Product,
                Counts = x.Counts,
                MeterTypeId = x.MeterTypeId,
                MeterTypeName = x.MeterTypeId == null ? null : items.GetValueOrDefault(x.MeterTypeId.Value),
                IsActive = x.IsActive,
                SortOrder = x.SortOrder,
                Comments = x.Comments
            }).ToList()
        };
    }
}
