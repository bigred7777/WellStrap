using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>
/// Saves and removes what is typed for a battery day (gauges, meter readings, run tickets, direct volumes)
/// and keeps the rules of each. It does not touch the stored daily volumes; the caller tells the
/// calculator what changed.
///
/// Each change is saved at once unless the caller passes <c>autoSave: false</c>. A sheet does that so
/// its rows are saved together or not at all; it must then touch a tank, a meter or a ticket only once
/// before saving, because a change not yet saved is not seen by the checks of the next.
/// </summary>
public class EntryManager : DomainService
{
    /// <summary>The time in the tenant's zone.</summary>
    private TenantClock TenantClock => LazyServiceProvider.LazyGetRequiredService<TenantClock>();

    private readonly IRepository<TankGauge, Guid> _gauges;
    private readonly IRepository<MeterReading, Guid> _readings;
    private readonly IRepository<RunTicket, Guid> _tickets;
    private readonly IRepository<DirectEntry, Guid> _directs;
    private readonly IRepository<StrapTable, Guid> _strapTables;
    private readonly EquipmentManager _equipment;

    public EntryManager(
        IRepository<TankGauge, Guid> gauges,
        IRepository<MeterReading, Guid> readings,
        IRepository<RunTicket, Guid> tickets,
        IRepository<DirectEntry, Guid> directs,
        IRepository<StrapTable, Guid> strapTables,
        EquipmentManager equipment)
    {
        _gauges = gauges;
        _readings = readings;
        _tickets = tickets;
        _directs = directs;
        _strapTables = strapTables;
        _equipment = equipment;
    }

    public DateOnly Today => TenantClock.Today;

    // Tank gauges

    public async Task<TankGauge> SetGaugeAsync(Battery battery, Tank tank, DateOnly date, GaugeValues values, bool mayChangeClosed, bool autoSave = true)
    {
        CheckOwner(battery, tank.BatteryId);
        CheckDay(battery, date, mayChangeClosed);
        CheckHeight(values.Height);
        if (values.WaterInOil < 0)
        {
            throw Negative("Water in oil");
        }

        var waterInOil = GaugingMath.Round(values.WaterInOil);
        if (waterInOil > 0)
        {
            if (tank.Product != TankProduct.Oil)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.WaterInOilNotOilTank);
            }

            var rows = StrapTable.RowsInForce(tank, await _strapTables.GetListAsync(x => x.TankId == tank.Id, includeDetails: true), date);
            if (waterInOil > GaugingMath.Round(TankTable.Barrels(values.Height, tank.BarrelsPerInch, rows)))
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.WaterInOilAboveVolume);
            }
        }

        var gauge = await _gauges.FirstOrDefaultAsync(x => x.TankId == tank.Id && x.Date == date);
        var isNew = gauge == null;
        if (isNew)
        {
            CheckActive(tank.IsActive);
            gauge = new TankGauge(GuidGenerator.Create(), tank.Id, battery.Id, date, CurrentTenant.Id);
        }

        gauge!.Height = values.Height;
        gauge.WaterInOil = waterInOil;
        gauge.SealOff = Text(values.SealOff);
        gauge.SealOn = Text(values.SealOn);
        gauge.Comments = Text(values.Comments);
        return isNew ? await _gauges.InsertAsync(gauge, autoSave: autoSave) : await _gauges.UpdateAsync(gauge, autoSave: autoSave);
    }

    /// <summary>True when there was a gauge to remove.</summary>
    public async Task<bool> RemoveGaugeAsync(Battery battery, Tank tank, DateOnly date, bool mayChangeClosed, bool autoSave = true)
    {
        CheckOwner(battery, tank.BatteryId);
        CheckDay(battery, date, mayChangeClosed);
        var gauge = await _gauges.FirstOrDefaultAsync(x => x.TankId == tank.Id && x.Date == date);
        if (gauge == null)
        {
            return false;
        }

        await _gauges.DeleteAsync(gauge, autoSave: autoSave);
        return true;
    }

    // Meter readings

    public async Task<MeterReading> SetReadingAsync(Battery battery, Meter meter, DateOnly date, ReadingValues values, bool mayChangeClosed, bool autoSave = true)
    {
        CheckOwner(battery, meter.BatteryId);
        CheckDay(battery, date, mayChangeClosed);
        if (values.Reading < 0)
        {
            throw Negative("A meter reading");
        }

        CheckRange(values.Reading, GaugingConsts.MaxReading, "The reading");
        CheckRange(values.Adjustment, GaugingConsts.MaxReading, "The adjustment");

        var reading = await _readings.FirstOrDefaultAsync(x => x.MeterId == meter.Id && x.Date == date);
        var isNew = reading == null;
        if (isNew)
        {
            CheckActive(meter.IsActive);
            reading = new MeterReading(GuidGenerator.Create(), meter.Id, battery.Id, date, CurrentTenant.Id);
        }

        reading!.Reading = GaugingMath.Round(values.Reading);
        reading.Adjustment = GaugingMath.Round(values.Adjustment);
        reading.Comments = Text(values.Comments);
        return isNew ? await _readings.InsertAsync(reading, autoSave: autoSave) : await _readings.UpdateAsync(reading, autoSave: autoSave);
    }

    /// <summary>True when there was a reading to remove.</summary>
    public async Task<bool> RemoveReadingAsync(Battery battery, Meter meter, DateOnly date, bool mayChangeClosed, bool autoSave = true)
    {
        CheckOwner(battery, meter.BatteryId);
        CheckDay(battery, date, mayChangeClosed);
        var reading = await _readings.FirstOrDefaultAsync(x => x.MeterId == meter.Id && x.Date == date);
        if (reading == null)
        {
            return false;
        }

        await _readings.DeleteAsync(reading, autoSave: autoSave);
        return true;
    }

    // Run tickets

    /// <summary>Adds a ticket, or changes the one with the given id. A ticket stays on its day; it may move to another tank of the battery.</summary>
    public async Task<RunTicket> SetTicketAsync(
        Battery battery, Tank tank, DateOnly date, Guid? ticketId, TicketValues values, bool mayChangeClosed,
        bool autoSave = true)
    {
        CheckOwner(battery, tank.BatteryId);
        CheckDay(battery, date, mayChangeClosed);

        if (values.TicketNumber.IsNullOrWhiteSpace())
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.TicketNumberMissing);
        }

        var number = Check.Length(values.TicketNumber.Trim(), nameof(values.TicketNumber), GaugingConsts.MaxTicketNumberLength)!;
        var hasHeights = values.OpeningHeight != null && values.ClosingHeight != null;
        var hasAnyHeight = values.OpeningHeight != null || values.ClosingHeight != null;
        if (hasHeights == (values.Barrels != null) || hasAnyHeight != hasHeights)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.TicketNeedsHeightsOrBarrels);
        }

        if (hasHeights)
        {
            CheckHeight(values.OpeningHeight!.Value);
            CheckHeight(values.ClosingHeight!.Value);
            if (values.ClosingHeight > values.OpeningHeight)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.TicketClosingAboveOpening);
            }
        }

        if (values.Barrels < 0)
        {
            throw Negative("Barrels");
        }

        if (values.BsAndW is < 0 or > 100)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.BsAndWOutOfRange);
        }

        CheckRange(values.Barrels ?? 0, GaugingConsts.MaxVolume, "Barrels");
        if (values.Gravity is < 0 or >= 1000)
        {
            throw OutOfRange("Gravity");
        }

        CheckRange(values.Temperature ?? 0, 999, "Temperature");

        RunTicket? ticket = null;
        if (ticketId != null)
        {
            ticket = await _tickets.GetAsync(ticketId.Value);
            CheckOwner(battery, ticket.BatteryId);
            if (ticket.Date != date)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.NotOnThisDay);
            }
        }

        if (ticket == null || ticket.TankId != tank.Id)
        {
            CheckActive(tank.IsActive);
        }

        var sameDay = await _tickets.GetListAsync(x => x.TankId == tank.Id && x.Date == date && x.Id != ticketId);
        if (sameDay.Any(x => string.Equals(x.TicketNumber, number, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.TicketNumberInUse).WithData("Number", number);
        }

        await _equipment.CheckItemAsync(values.DispositionId, ListKind.RunTicketDisposition, "disposition", ticket?.DispositionId);
        await _equipment.CheckItemAsync(
            values.PurchaserTransporterId, ListKind.PurchaserTransporter, "purchaser or transporter", ticket?.PurchaserTransporterId);

        var isNew = ticket == null;
        ticket ??= new RunTicket(GuidGenerator.Create(), tank.Id, battery.Id, date, CurrentTenant.Id);
        ticket.TankId = tank.Id;
        ticket.TicketNumber = number;
        ticket.OpeningHeight = values.OpeningHeight;
        ticket.ClosingHeight = values.ClosingHeight;
        ticket.Barrels = values.Barrels == null ? null : GaugingMath.Round(values.Barrels.Value);
        ticket.DispositionId = values.DispositionId;
        ticket.PurchaserTransporterId = values.PurchaserTransporterId;
        // Rounded as the database keeps them, so what was just saved and what is read back are the same.
        ticket.BsAndW = values.BsAndW == null ? null : GaugingMath.Round(values.BsAndW.Value);
        ticket.Gravity = values.Gravity == null ? null : GaugingMath.Round(values.Gravity.Value);
        ticket.Temperature = values.Temperature == null ? null : Math.Round(values.Temperature.Value, 1, MidpointRounding.AwayFromZero);
        ticket.SealOff = Text(values.SealOff);
        ticket.SealOn = Text(values.SealOn);
        ticket.Time = values.Time;
        ticket.Comments = Text(values.Comments);
        return isNew ? await _tickets.InsertAsync(ticket, autoSave: autoSave) : await _tickets.UpdateAsync(ticket, autoSave: autoSave);
    }

    public async Task RemoveTicketAsync(Battery battery, RunTicket ticket, bool mayChangeClosed, bool autoSave = true)
    {
        CheckOwner(battery, ticket.BatteryId);
        CheckDay(battery, ticket.Date, mayChangeClosed);
        await _tickets.DeleteAsync(ticket, autoSave: autoSave);
    }

    // Direct entries

    public async Task<DirectEntry> SetDirectAsync(Battery battery, DateOnly date, DirectValues values, bool mayChangeClosed, bool autoSave = true)
    {
        CheckDay(battery, date, mayChangeClosed);
        CheckRange(values.Oil, GaugingConsts.MaxVolume, "Oil");
        CheckRange(values.Water, GaugingConsts.MaxVolume, "Water");
        CheckRange(values.Gas, GaugingConsts.MaxVolume, "Gas");
        var entry = await _directs.FirstOrDefaultAsync(x => x.BatteryId == battery.Id && x.Date == date);
        var isNew = entry == null;
        entry ??= new DirectEntry(GuidGenerator.Create(), battery.Id, date, CurrentTenant.Id);
        entry.Oil = GaugingMath.Round(values.Oil);
        entry.Water = GaugingMath.Round(values.Water);
        entry.Gas = GaugingMath.Round(values.Gas);
        entry.Comments = Text(values.Comments);
        return isNew ? await _directs.InsertAsync(entry, autoSave: autoSave) : await _directs.UpdateAsync(entry, autoSave: autoSave);
    }

    /// <summary>True when there was a direct entry to remove.</summary>
    public async Task<bool> RemoveDirectAsync(Battery battery, DateOnly date, bool mayChangeClosed, bool autoSave = true)
    {
        CheckDay(battery, date, mayChangeClosed);
        var entry = await _directs.FirstOrDefaultAsync(x => x.BatteryId == battery.Id && x.Date == date);
        if (entry == null)
        {
            return false;
        }

        await _directs.DeleteAsync(entry, autoSave: autoSave);
        return true;
    }

    // Rules shared by every entry

    private void CheckDay(Battery battery, DateOnly date, bool mayChangeClosed)
    {
        if (date > Today)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.FutureDate);
        }

        if (battery.IsClosedOn(date) && !mayChangeClosed)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.PeriodClosed)
                .WithData("Through", battery.ClosedThrough!.Value.ToString("MMM d, yyyy"));
        }
    }

    private static void CheckOwner(Battery battery, Guid batteryId)
    {
        if (battery.Id != batteryId)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.NotInThisBattery);
        }
    }

    private static void CheckActive(bool isActive)
    {
        if (!isActive)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.InactiveEquipment);
        }
    }

    private static void CheckHeight(decimal height)
    {
        if (!TankTable.IsValidHeight(height))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.InvalidHeight);
        }
    }

    private static void CheckRange(decimal value, decimal most, string field)
    {
        if (Math.Abs(value) > most)
        {
            throw OutOfRange(field);
        }
    }

    private static BusinessException OutOfRange(string field) =>
        new BusinessException(WellStrapDomainErrorCodes.Gauging.OutOfRange).WithData("Field", field);

    private static BusinessException Negative(string field) =>
        new BusinessException(WellStrapDomainErrorCodes.Gauging.NegativeValue).WithData("Field", field);

    private static string? Text(string? value) => value.IsNullOrWhiteSpace() ? null : value!.Trim();
}
