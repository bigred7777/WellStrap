using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Gauging;

[Authorize(WellStrapPermissions.Gauging.Default)]
public class GaugingAppService : WellStrapAppService, IGaugingAppService
{
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<Operator, Guid> _operators;
    private readonly IRepository<ListItem, Guid> _items;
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
    private readonly EntryManager _entries;
    private readonly GaugingCalculator _calculator;
    private readonly IPermissionChecker _permissions;

    public GaugingAppService(
        IRepository<Battery, Guid> batteries,
        IRepository<Operator, Guid> operators,
        IRepository<ListItem, Guid> items,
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
        EntryManager entries,
        GaugingCalculator calculator,
        IPermissionChecker permissions)
    {
        _batteries = batteries;
        _operators = operators;
        _items = items;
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
        _entries = entries;
        _calculator = calculator;
        _permissions = permissions;
    }

    public async Task<ListResultDto<BatteryDayDto>> GetBatteriesAsync(GetGaugingBatteriesInput input)
    {
        var date = input.Date;
        var filter = input.Filter?.Trim();
        var visible = await Scope.VisibleBatteryIdsAsync();
        var batteries = (await _batteries.GetListAsync(x => x.IsActive && (input.RouteId == null || x.RouteId == input.RouteId)))
            .Where(x => visible == null || visible.Contains(x.Id))
            .Where(x => filter.IsNullOrEmpty() || x.Name.Contains(filter!, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var ids = batteries.Select(x => x.Id).ToList();
        var operatorIds = batteries.Select(x => x.OperatorId).Distinct().ToList();
        var operators = (await _operators.GetListAsync(x => operatorIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);
        var routeIds = batteries.Select(x => x.RouteId).Where(x => x != null).Distinct().ToList();
        var routes = (await _items.GetListAsync(x => routeIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);

        // What a day needs: a gauge of every active oil and water tank, a reading of every active meter that counts.
        var tanks = (await _tanks.GetListAsync(x => ids.Contains(x.BatteryId) && x.IsActive && x.Product != TankProduct.Other))
            .ToLookup(x => x.BatteryId, x => x.Id);
        var meters = (await _meters.GetListAsync(x => ids.Contains(x.BatteryId) && x.IsActive && x.Counts != MeterCounts.NotCounted
                                                      && x.Product != MeterProduct.Other))
            .ToLookup(x => x.BatteryId, x => x.Id);
        var gauged = (await _gauges.GetListAsync(x => ids.Contains(x.BatteryId) && x.Date == date)).ToLookup(x => x.BatteryId, x => x.TankId);
        var read = (await _readings.GetListAsync(x => ids.Contains(x.BatteryId) && x.Date == date)).ToLookup(x => x.BatteryId, x => x.MeterId);
        var tickets = (await _tickets.GetListAsync(x => ids.Contains(x.BatteryId) && x.Date == date)).ToLookup(x => x.BatteryId);
        var directs = (await _directs.GetListAsync(x => ids.Contains(x.BatteryId) && x.Date == date)).Select(x => x.BatteryId).ToHashSet();
        var production = (await _production.GetListAsync(x => ids.Contains(x.BatteryId) && x.Date == date)).ToDictionary(x => x.BatteryId);

        var rows = batteries.Select(battery =>
        {
            var id = battery.Id;
            var required = tanks[id].Count() + meters[id].Count();
            var entered = tanks[id].Intersect(gauged[id]).Count() + meters[id].Intersect(read[id]).Count();
            var anything = gauged[id].Any() || read[id].Any() || tickets[id].Any() || directs.Contains(id);
            var done = required == 0 ? directs.Contains(id) : entered == required;
            production.TryGetValue(id, out var day);
            return new BatteryDayDto
            {
                Id = id,
                Name = battery.Name,
                OperatorName = operators.GetValueOrDefault(battery.OperatorId) ?? "",
                RouteId = battery.RouteId,
                RouteName = battery.RouteId == null ? null : routes.GetValueOrDefault(battery.RouteId.Value),
                State = done ? DayState.Done : anything ? DayState.Partial : DayState.NotStarted,
                Required = required,
                Entered = entered,
                TicketCount = tickets[id].Count(),
                HasDirect = directs.Contains(id),
                Oil = day?.Oil,
                Water = day?.Water,
                Gas = day?.Gas,
                IsOilEstimated = day?.IsOilEstimated ?? false,
                IsWaterEstimated = day?.IsWaterEstimated ?? false,
                IsGasEstimated = day?.IsGasEstimated ?? false,
                IsClosed = battery.IsClosedOn(date),
                ClosedThrough = battery.ClosedThrough
            };
        });

        return new ListResultDto<BatteryDayDto>(rows
            .OrderBy(x => x.RouteName == null)
            .ThenBy(x => x.RouteName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList());
    }

    public async Task<SheetDto> GetSheetAsync(Guid id, GetSheetInput input)
    {
        var battery = await Scope.BatteryAsync(id);
        CheckNotFuture(input.Date);
        return await BuildSheetAsync(battery, input.Date);
    }

    [Authorize(WellStrapPermissions.Gauging.Enter)]
    public async Task<SheetDto> SaveSheetAsync(Guid id, SaveSheetDto input)
    {
        var battery = await Scope.BatteryAsync(id);
        var date = input.Date;
        CheckNotFuture(date);
        if (Version(await LoadDayAsync(id, date)) != input.Version)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.SheetChanged);
        }

        // Nothing below is saved until every row has passed, so one bad row saves nothing. Each tank, meter
        // and ticket is therefore touched once only.
        var newNumbers = input.Tickets.Where(x => !x.Remove).Select(x => (x.TankId, Number: x.TicketNumber?.Trim().ToUpperInvariant())).ToList();
        if (newNumbers.Distinct().Count() != newNumbers.Count)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.TicketNumberInUse)
                .WithData("Number", newNumbers.GroupBy(x => x).First(x => x.Count() > 1).Key.Number ?? "");
        }

        if (input.Gauges.Select(x => x.TankId).Distinct().Count() != input.Gauges.Count
            || input.Readings.Select(x => x.MeterId).Distinct().Count() != input.Readings.Count
            || input.Tickets.Where(x => x.Id != null).Select(x => x.Id).Distinct().Count() != input.Tickets.Count(x => x.Id != null))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.DuplicateRow);
        }

        var mayChangeClosed = await _permissions.IsGrantedAsync(WellStrapPermissions.Gauging.Close);
        var tanks = (await _tanks.GetListAsync(x => x.BatteryId == id)).ToDictionary(x => x.Id);
        var meters = (await _meters.GetListAsync(x => x.BatteryId == id)).ToDictionary(x => x.Id);
        Tank TankOf(Guid tankId) => tanks.GetValueOrDefault(tankId) ?? throw NotInThisBattery();

        foreach (var gauge in input.Gauges)
        {
            var tank = TankOf(gauge.TankId);
            if (gauge.Remove)
            {
                await _entries.RemoveGaugeAsync(battery, tank, date, mayChangeClosed, autoSave: false);
            }
            else
            {
                var height = gauge.Height ?? throw new BusinessException(WellStrapDomainErrorCodes.Gauging.InvalidHeight);
                await _entries.SetGaugeAsync(
                    battery, tank, date, new GaugeValues(height, gauge.WaterInOil, gauge.SealOff, gauge.SealOn, gauge.Comments),
                    mayChangeClosed, autoSave: false);
            }
        }

        foreach (var reading in input.Readings)
        {
            var meter = meters.GetValueOrDefault(reading.MeterId) ?? throw NotInThisBattery();
            if (reading.Remove)
            {
                await _entries.RemoveReadingAsync(battery, meter, date, mayChangeClosed, autoSave: false);
            }
            else
            {
                var value = reading.Reading ?? throw new BusinessException(WellStrapDomainErrorCodes.Gauging.ReadingMissing);
                await _entries.SetReadingAsync(
                    battery, meter, date, new ReadingValues(value, reading.Adjustment, reading.Comments), mayChangeClosed, autoSave: false);
            }
        }

        foreach (var ticket in input.Tickets)
        {
            if (ticket.Remove)
            {
                if (ticket.Id == null)
                {
                    continue;
                }

                var existing = await _tickets.GetAsync(ticket.Id.Value);
                if (existing.BatteryId == id && existing.Date != date)
                {
                    throw new BusinessException(WellStrapDomainErrorCodes.Gauging.NotOnThisDay);
                }

                await _entries.RemoveTicketAsync(battery, existing, mayChangeClosed, autoSave: false);
                continue;
            }

            await _entries.SetTicketAsync(
                battery, TankOf(ticket.TankId), date, ticket.Id,
                new TicketValues(
                    ticket.TicketNumber ?? "", ticket.OpeningHeight, ticket.ClosingHeight, ticket.Barrels, ticket.DispositionId,
                    ticket.PurchaserTransporterId, ticket.BsAndW, ticket.Gravity, ticket.Temperature, ticket.SealOff, ticket.SealOn,
                    ticket.Time, ticket.Comments),
                mayChangeClosed, autoSave: false);
        }

        if (input.Direct is { Remove: true })
        {
            await _entries.RemoveDirectAsync(battery, date, mayChangeClosed, autoSave: false);
        }
        else if (input.Direct != null)
        {
            await _entries.SetDirectAsync(
                battery, date, new DirectValues(input.Direct.Oil, input.Direct.Water, input.Direct.Gas, input.Direct.Comments),
                mayChangeClosed, autoSave: false);
        }

        await CurrentUnitOfWork!.SaveChangesAsync();

        foreach (var gauge in input.Gauges)
        {
            await _calculator.TankChangedAsync(gauge.TankId, date);
        }

        foreach (var reading in input.Readings)
        {
            await _calculator.MeterChangedAsync(reading.MeterId, date);
        }

        if (input.Tickets.Count > 0 || input.Direct != null)
        {
            await _calculator.BatteryDayChangedAsync(id, date);
        }

        return await BuildSheetAsync(battery, date);
    }

    [Authorize(WellStrapPermissions.Gauging.Close)]
    public async Task<ClosingDto> CloseAsync(Guid id, CloseDto input)
    {
        var battery = await Scope.BatteryAsync(id);
        if (input.ClosedThrough > Today)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.CloseAfterToday);
        }

        battery.ClosedThrough = input.ClosedThrough;
        await _batteries.UpdateAsync(battery, autoSave: true);
        return new ClosingDto { BatteryId = id, ClosedThrough = battery.ClosedThrough };
    }

    [Authorize(WellStrapPermissions.Gauging.Close)]
    public async Task<RecalculateResultDto> RecalculateAsync(Guid id)
    {
        await Scope.BatteryAsync(id);
        return new RecalculateResultDto { RowsChanged = await _calculator.RebuildBatteryAsync(id) };
    }

    private DateOnly Today => TenantClock.Today;

    private void CheckNotFuture(DateOnly date)
    {
        if (date > Today)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.FutureDate);
        }
    }

    private static BusinessException NotInThisBattery() => new(WellStrapDomainErrorCodes.Gauging.NotInThisBattery);

    /// <summary>What has been entered for a battery on a day.</summary>
    private record DayEntries(List<TankGauge> Gauges, List<MeterReading> Readings, List<RunTicket> Tickets, DirectEntry? Direct);

    private async Task<DayEntries> LoadDayAsync(Guid batteryId, DateOnly date) => new(
        await _gauges.GetListAsync(x => x.BatteryId == batteryId && x.Date == date),
        await _readings.GetListAsync(x => x.BatteryId == batteryId && x.Date == date),
        await _tickets.GetListAsync(x => x.BatteryId == batteryId && x.Date == date),
        await _directs.FirstOrDefaultAsync(x => x.BatteryId == batteryId && x.Date == date));

    /// <summary>
    /// A short stand-in for the day's entries: it changes when any of them is added, changed or removed.
    /// Numbers are written the same way whether they were just typed or read back from the database.
    /// </summary>
    private static string Version(DayEntries day)
    {
        static string N(decimal? value) => value?.ToString("0.####", CultureInfo.InvariantCulture) ?? "";
        var text = new StringBuilder();
        foreach (var x in day.Gauges.OrderBy(x => x.TankId))
        {
            text.Append($"g|{x.TankId:N}|{N(x.Height)}|{N(x.WaterInOil)}|{x.SealOff}|{x.SealOn}|{x.Comments}\n");
        }

        foreach (var x in day.Readings.OrderBy(x => x.MeterId))
        {
            text.Append($"r|{x.MeterId:N}|{N(x.Reading)}|{N(x.Adjustment)}|{x.Comments}\n");
        }

        foreach (var x in day.Tickets.OrderBy(x => x.Id))
        {
            text.Append(
                $"t|{x.Id:N}|{x.TankId:N}|{x.TicketNumber}|{N(x.OpeningHeight)}|{N(x.ClosingHeight)}|{N(x.Barrels)}|{x.DispositionId:N}|" +
                $"{x.PurchaserTransporterId:N}|{N(x.BsAndW)}|{N(x.Gravity)}|{N(x.Temperature)}|{x.SealOff}|{x.SealOn}|{x.Time:HH\\:mm}|{x.Comments}\n");
        }

        if (day.Direct != null)
        {
            text.Append($"d|{N(day.Direct.Oil)}|{N(day.Direct.Water)}|{N(day.Direct.Gas)}|{day.Direct.Comments}\n");
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }

    private async Task<SheetDto> BuildSheetAsync(Battery battery, DateOnly date)
    {
        var id = battery.Id;
        var yesterday = date.AddDays(-1);
        var day = await LoadDayAsync(id, date);
        var gauges = day.Gauges.ToDictionary(x => x.TankId);
        var readings = day.Readings.ToDictionary(x => x.MeterId);
        var allTanks = (await _tanks.GetListAsync(x => x.BatteryId == id)).ToDictionary(x => x.Id);
        var tanks = allTanks.Values.Where(x => x.IsActive || gauges.ContainsKey(x.Id))
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var meters = (await _meters.GetListAsync(x => x.BatteryId == id)).Where(x => x.IsActive || readings.ContainsKey(x.Id))
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var tankIds = allTanks.Keys.ToList();
        var tables = await _strapTables.GetListAsync(x => tankIds.Contains(x.TankId), includeDetails: true);
        var tankDays = (await _tankVolumes.GetListAsync(x => x.BatteryId == id && x.Date == date)).ToDictionary(x => x.TankId);
        var meterDays = (await _meterVolumes.GetListAsync(x => x.BatteryId == id && x.Date == date)).ToDictionary(x => x.MeterId);
        var production = await _production.GetListAsync(x => x.BatteryId == id && (x.Date == date || x.Date == yesterday));
        var options = await _items.GetListAsync(x => x.Kind == ListKind.RunTicketDisposition || x.Kind == ListKind.PurchaserTransporter);
        var mayEnter = await _permissions.IsGrantedAsync(WellStrapPermissions.Gauging.Enter);
        var mayChangeClosed = await _permissions.IsGrantedAsync(WellStrapPermissions.Gauging.Close);
        var isClosed = battery.IsClosedOn(date);

        var sheet = new SheetDto
        {
            BatteryId = id,
            BatteryName = battery.Name,
            RouteName = battery.RouteId == null ? null : (await _items.FindAsync(battery.RouteId.Value))?.Name,
            Date = date,
            IsClosed = isClosed,
            ClosedThrough = battery.ClosedThrough,
            CanChange = mayEnter && (!isClosed || mayChangeClosed),
            Version = Version(day),
            Direct = day.Direct == null
                ? null
                : new SheetDirectDto { Oil = day.Direct.Oil, Water = day.Direct.Water, Gas = day.Direct.Gas, Comments = day.Direct.Comments },
            Production = Map(production.FirstOrDefault(x => x.Date == date)),
            PreviousProduction = Map(production.FirstOrDefault(x => x.Date == yesterday)),
            Dispositions = Options(options, ListKind.RunTicketDisposition),
            PurchasersTransporters = Options(options, ListKind.PurchaserTransporter)
        };

        var gaugeQuery = await _gauges.GetQueryableAsync();
        foreach (var tank in tanks)
        {
            var before = await AsyncExecuter.FirstOrDefaultAsync(
                gaugeQuery.Where(x => x.TankId == tank.Id && x.Date < date).OrderByDescending(x => x.Date));
            gauges.TryGetValue(tank.Id, out var gauge);
            tankDays.TryGetValue(tank.Id, out var stored);
            var tankTables = tables.Where(x => x.TankId == tank.Id).ToList();
            sheet.Tanks.Add(new SheetTankDto
            {
                TankId = tank.Id,
                Name = tank.Name,
                Product = tank.Product,
                NominalCapacity = tank.NominalCapacity,
                BarrelsPerInch = tank.BarrelsPerInch,
                IsActive = tank.IsActive,
                StrapRows = StrapTable.RowsInForce(tank, tankTables, date)?
                    .Select(x => new StrapRowDto { Height = x.Height, Barrels = x.Barrels, BarrelsPerInch = x.BarrelsPerInch }).ToList(),
                PreviousDate = before?.Date,
                PreviousHeight = before?.Height,
                PreviousVolume = before == null ? null : GaugingRules.TankBarrels(tank, tankTables, before.Date, before.Height),
                PreviousWaterInOil = before?.WaterInOil,
                Height = gauge?.Height,
                WaterInOil = gauge?.WaterInOil,
                SealOff = gauge?.SealOff,
                SealOn = gauge?.SealOn,
                Comments = gauge?.Comments,
                Volume = stored?.Volume,
                IsEstimated = stored?.IsEstimated ?? false
            });
        }

        var readingQuery = await _readings.GetQueryableAsync();
        foreach (var meter in meters)
        {
            var before = await AsyncExecuter.FirstOrDefaultAsync(
                readingQuery.Where(x => x.MeterId == meter.Id && x.Date < date).OrderByDescending(x => x.Date));
            readings.TryGetValue(meter.Id, out var reading);
            meterDays.TryGetValue(meter.Id, out var stored);
            sheet.Meters.Add(new SheetMeterDto
            {
                MeterId = meter.Id,
                Name = meter.Name,
                Product = meter.Product,
                Counts = meter.Counts,
                IsActive = meter.IsActive,
                PreviousDate = before?.Date,
                PreviousReading = before?.Reading,
                Reading = reading?.Reading,
                Adjustment = reading?.Adjustment,
                Comments = reading?.Comments,
                Volume = stored?.Volume,
                IsEstimated = stored?.IsEstimated ?? false
            });
        }

        sheet.Tickets = day.Tickets
            .OrderBy(x => x.Time == null).ThenBy(x => x.Time).ThenBy(x => x.TicketNumber, StringComparer.OrdinalIgnoreCase)
            .Select(x => new SheetTicketDto
            {
                Id = x.Id,
                TankId = x.TankId,
                TicketNumber = x.TicketNumber,
                OpeningHeight = x.OpeningHeight,
                ClosingHeight = x.ClosingHeight,
                Barrels = x.Barrels,
                ComputedBarrels = allTanks.TryGetValue(x.TankId, out var tank)
                    ? GaugingRules.TicketBarrels(x, tank, tables.Where(t => t.TankId == x.TankId).ToList())
                    : x.Barrels ?? 0,
                DispositionId = x.DispositionId,
                PurchaserTransporterId = x.PurchaserTransporterId,
                BsAndW = x.BsAndW,
                Gravity = x.Gravity,
                Temperature = x.Temperature,
                SealOff = x.SealOff,
                SealOn = x.SealOn,
                Time = x.Time,
                Comments = x.Comments
            }).ToList();
        return sheet;
    }

    private static List<SheetOptionDto> Options(IEnumerable<ListItem> items, ListKind kind) => items
        .Where(x => x.Kind == kind)
        .OrderBy(x => x.SortOrder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
        .Select(x => new SheetOptionDto { Id = x.Id, Name = x.Name, IsActive = x.IsActive })
        .ToList();

    private static ProductionDto? Map(BatteryDailyProduction? x) => x == null
        ? null
        : new ProductionDto
        {
            Date = x.Date,
            Oil = x.Oil,
            Water = x.Water,
            Gas = x.Gas,
            OilStock = x.OilStock,
            OilPreviousStock = x.OilPreviousStock,
            OilMeters = x.OilMeters,
            OilTickets = x.OilTickets,
            OilDirect = x.OilDirect,
            WaterStock = x.WaterStock,
            WaterPreviousStock = x.WaterPreviousStock,
            WaterMeters = x.WaterMeters,
            WaterTickets = x.WaterTickets,
            WaterDirect = x.WaterDirect,
            GasMeters = x.GasMeters,
            GasDirect = x.GasDirect,
            IsOilEstimated = x.IsOilEstimated,
            IsWaterEstimated = x.IsWaterEstimated,
            IsGasEstimated = x.IsGasEstimated
        };
}
