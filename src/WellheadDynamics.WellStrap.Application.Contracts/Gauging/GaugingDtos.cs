using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace WellheadDynamics.WellStrap.Gauging;

public class GetGaugingBatteriesInput
{
    public DateOnly Date { get; set; }
    public Guid? RouteId { get; set; }

    /// <summary>Part of a battery name.</summary>
    public string? Filter { get; set; }
}

/// <summary>One battery on the gauging list for a day: how far its entries have got, and what it made.</summary>
public class BatteryDayDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public string OperatorName { get; set; } = null!;
    public Guid? RouteId { get; set; }
    public string? RouteName { get; set; }
    public DayState State { get; set; }

    /// <summary>How many oil and water tanks and counted or deducted meters the day needs.</summary>
    public int Required { get; set; }

    /// <summary>How many of those have a gauge or a reading.</summary>
    public int Entered { get; set; }

    public int TicketCount { get; set; }
    public bool HasDirect { get; set; }

    /// <summary>Null when the day has no figure yet.</summary>
    public decimal? Oil { get; set; }

    public decimal? Water { get; set; }
    public decimal? Gas { get; set; }
    public bool IsOilEstimated { get; set; }
    public bool IsWaterEstimated { get; set; }
    public bool IsGasEstimated { get; set; }
    public bool IsClosed { get; set; }
    public DateOnly? ClosedThrough { get; set; }
}

public class GetSheetInput
{
    public DateOnly Date { get; set; }
}

/// <summary>Everything about one battery and day: what is to be entered, what has been, and what it comes to.</summary>
public class SheetDto
{
    public Guid BatteryId { get; set; }
    public string BatteryName { get; set; } = null!;
    public string? RouteName { get; set; }
    public DateOnly Date { get; set; }
    public bool IsClosed { get; set; }
    public DateOnly? ClosedThrough { get; set; }

    /// <summary>Whether this user may save this day.</summary>
    public bool CanChange { get; set; }

    /// <summary>Stands for the day's entries as they are now. Sent back with a save, which is refused if they have changed since.</summary>
    public string Version { get; set; } = null!;

    public List<SheetTankDto> Tanks { get; set; } = new();
    public List<SheetMeterDto> Meters { get; set; } = new();
    public List<SheetTicketDto> Tickets { get; set; } = new();
    public SheetDirectDto? Direct { get; set; }

    /// <summary>The day's stored production with its parts, when the day has any.</summary>
    public ProductionDto? Production { get; set; }

    /// <summary>The day before, for comparison.</summary>
    public ProductionDto? PreviousProduction { get; set; }

    public List<SheetOptionDto> Dispositions { get; set; } = new();
    public List<SheetOptionDto> PurchasersTransporters { get; set; } = new();
}

public class SheetOptionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; }
}

public class SheetTankDto
{
    public Guid TankId { get; set; }
    public string Name { get; set; } = null!;
    public TankProduct Product { get; set; }
    public decimal? NominalCapacity { get; set; }
    public decimal BarrelsPerInch { get; set; }
    public bool IsActive { get; set; }

    /// <summary>The strap table in force on the day, when the tank uses one. Otherwise the factor gives the barrels.</summary>
    public List<StrapRowDto>? StrapRows { get; set; }

    /// <summary>The last gauge before the day, which is yesterday's unless days were missed.</summary>
    public DateOnly? PreviousDate { get; set; }

    public decimal? PreviousHeight { get; set; }
    public decimal? PreviousVolume { get; set; }
    public decimal? PreviousWaterInOil { get; set; }

    public decimal? Height { get; set; }
    public decimal? WaterInOil { get; set; }
    public string? SealOff { get; set; }
    public string? SealOn { get; set; }
    public string? Comments { get; set; }

    /// <summary>The stored barrels for the day: from the gauge, or an estimate when the day lies between two gauges.</summary>
    public decimal? Volume { get; set; }

    public bool IsEstimated { get; set; }
}

public class SheetMeterDto
{
    public Guid MeterId { get; set; }
    public string Name { get; set; } = null!;
    public MeterProduct Product { get; set; }
    public MeterCounts Counts { get; set; }
    public bool IsActive { get; set; }
    public DateOnly? PreviousDate { get; set; }
    public decimal? PreviousReading { get; set; }
    public decimal? Reading { get; set; }
    public decimal? Adjustment { get; set; }
    public string? Comments { get; set; }
    public decimal? Volume { get; set; }
    public bool IsEstimated { get; set; }
}

public class SheetTicketDto : EntityDto<Guid>
{
    public Guid TankId { get; set; }
    public string TicketNumber { get; set; } = null!;
    public decimal? OpeningHeight { get; set; }
    public decimal? ClosingHeight { get; set; }

    /// <summary>The barrels typed on the ticket, when it was not entered by gauges.</summary>
    public decimal? Barrels { get; set; }

    /// <summary>The barrels the ticket counts for: as typed, or from its gauges.</summary>
    public decimal ComputedBarrels { get; set; }

    public Guid? DispositionId { get; set; }
    public Guid? PurchaserTransporterId { get; set; }
    public decimal? BsAndW { get; set; }
    public decimal? Gravity { get; set; }
    public decimal? Temperature { get; set; }
    public string? SealOff { get; set; }
    public string? SealOn { get; set; }
    public TimeOnly? Time { get; set; }
    public string? Comments { get; set; }
}

public class SheetDirectDto
{
    public decimal Oil { get; set; }
    public decimal Water { get; set; }
    public decimal Gas { get; set; }
    public string? Comments { get; set; }
}

/// <summary>A battery's oil, water and gas for a day, each with the parts it is the sum of.</summary>
public class ProductionDto
{
    public DateOnly Date { get; set; }
    public decimal Oil { get; set; }
    public decimal Water { get; set; }
    public decimal Gas { get; set; }
    public decimal OilStock { get; set; }
    public decimal OilPreviousStock { get; set; }
    public decimal OilMeters { get; set; }
    public decimal OilTickets { get; set; }
    public decimal OilDirect { get; set; }
    public decimal WaterStock { get; set; }
    public decimal WaterPreviousStock { get; set; }
    public decimal WaterMeters { get; set; }
    public decimal WaterTickets { get; set; }
    public decimal WaterDirect { get; set; }
    public decimal GasMeters { get; set; }
    public decimal GasDirect { get; set; }
    public bool IsOilEstimated { get; set; }
    public bool IsWaterEstimated { get; set; }
    public bool IsGasEstimated { get; set; }
}

/// <summary>What changed on a sheet. Rows that were not touched are left out.</summary>
public class SaveSheetDto
{
    public DateOnly Date { get; set; }

    [Required]
    public string Version { get; set; } = null!;

    public List<SaveGaugeDto> Gauges { get; set; } = new();
    public List<SaveReadingDto> Readings { get; set; } = new();
    public List<SaveTicketDto> Tickets { get; set; } = new();

    /// <summary>Absent when the direct entry was not touched.</summary>
    public SaveDirectDto? Direct { get; set; }
}

public class SaveGaugeDto
{
    public Guid TankId { get; set; }

    /// <summary>Take the day's gauge of this tank away.</summary>
    public bool Remove { get; set; }

    /// <summary>Inches.</summary>
    public decimal? Height { get; set; }

    public decimal WaterInOil { get; set; }

    [StringLength(GaugingConsts.MaxSealLength)]
    public string? SealOff { get; set; }

    [StringLength(GaugingConsts.MaxSealLength)]
    public string? SealOn { get; set; }

    [StringLength(GaugingConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class SaveReadingDto
{
    public Guid MeterId { get; set; }
    public bool Remove { get; set; }
    public decimal? Reading { get; set; }
    public decimal Adjustment { get; set; }

    [StringLength(GaugingConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class SaveTicketDto
{
    /// <summary>The ticket to change or remove. Absent for a new ticket.</summary>
    public Guid? Id { get; set; }

    public bool Remove { get; set; }
    public Guid TankId { get; set; }

    [StringLength(GaugingConsts.MaxTicketNumberLength)]
    public string? TicketNumber { get; set; }

    public decimal? OpeningHeight { get; set; }
    public decimal? ClosingHeight { get; set; }
    public decimal? Barrels { get; set; }
    public Guid? DispositionId { get; set; }
    public Guid? PurchaserTransporterId { get; set; }
    public decimal? BsAndW { get; set; }
    public decimal? Gravity { get; set; }
    public decimal? Temperature { get; set; }

    [StringLength(GaugingConsts.MaxSealLength)]
    public string? SealOff { get; set; }

    [StringLength(GaugingConsts.MaxSealLength)]
    public string? SealOn { get; set; }

    public TimeOnly? Time { get; set; }

    [StringLength(GaugingConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class SaveDirectDto
{
    public bool Remove { get; set; }
    public decimal Oil { get; set; }
    public decimal Water { get; set; }
    public decimal Gas { get; set; }

    [StringLength(GaugingConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class CloseDto
{
    /// <summary>The last closed day. Absent to open the battery again.</summary>
    public DateOnly? ClosedThrough { get; set; }
}

public class ClosingDto
{
    public Guid BatteryId { get; set; }
    public DateOnly? ClosedThrough { get; set; }
}

public class RecalculateResultDto
{
    /// <summary>How many stored daily rows had to be added, changed or removed. None, when all was well.</summary>
    public int RowsChanged { get; set; }
}
