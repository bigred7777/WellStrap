using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.PumpingUnits;

/// <summary>The weights on one crank position, typed as found.</summary>
public class CounterweightDto
{
    [StringLength(PumpingUnitConsts.MaxWeightLength)]
    public string? Main { get; set; }

    [StringLength(PumpingUnitConsts.MaxWeightLength)]
    public string? Auxiliary { get; set; }

    /// <summary>Inches from the end of the crank.</summary>
    public decimal? FromEnd { get; set; }
}

/// <summary>A unit's nameplate, motor and drive. Torque is thousand inch-pounds, structure hundred pounds, strokes and sheaves inches.</summary>
public class PumpingUnitFieldsDto
{
    public DateOnly SetOn { get; set; }

    /// <summary>The last day it stood. Empty while it stands.</summary>
    public DateOnly? TakenOff { get; set; }

    [StringLength(PumpingUnitConsts.MaxNameLength)]
    public string? Maker { get; set; }

    [StringLength(PumpingUnitConsts.MaxNameLength)]
    public string? Type { get; set; }

    /// <summary>As on the nameplate. One with the usual three numbers fills the three ratings where they are empty.</summary>
    [StringLength(PumpingUnitConsts.MaxDesignationLength)]
    public string? Designation { get; set; }

    public decimal? PeakTorque { get; set; }
    public decimal? StructureRating { get; set; }
    public decimal? MaxStroke { get; set; }

    /// <summary>The stroke lengths the unit offers, up to six.</summary>
    public List<decimal> Strokes { get; set; } = new();

    public decimal? StrokeInUse { get; set; }
    public decimal? GearRatio { get; set; }
    public UnitRotation? Rotation { get; set; }
    public Counterbalance? Counterbalance { get; set; }

    [StringLength(PumpingUnitConsts.MaxSerialLength)]
    public string? SerialNumber { get; set; }

    [StringLength(PumpingUnitConsts.MaxSerialLength)]
    public string? GearboxSerial { get; set; }

    public int? YearBuilt { get; set; }

    /// <summary>Four, in order: lead left, lead right, lag left, lag right.</summary>
    public List<CounterweightDto> Counterweights { get; set; } = new();

    public MotorKind? MotorKind { get; set; }

    [StringLength(PumpingUnitConsts.MaxNameLength)]
    public string? MotorMaker { get; set; }

    public decimal? Horsepower { get; set; }
    public decimal? MotorRpm { get; set; }

    [StringLength(PumpingUnitConsts.MaxSerialLength)]
    public string? MotorFrame { get; set; }

    [StringLength(PumpingUnitConsts.MaxSerialLength)]
    public string? MotorSerial { get; set; }

    public decimal? MotorSheave { get; set; }
    public decimal? UnitSheave { get; set; }
    public int? BeltCount { get; set; }

    [StringLength(PumpingUnitConsts.MaxSerialLength)]
    public string? BeltSize { get; set; }

    [StringLength(PumpingUnitConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class SavePumpingUnitDto : PumpingUnitFieldsDto
{
    /// <summary>Read when a unit is added. A unit stays on its completion.</summary>
    public Guid CompletionId { get; set; }
}

public class TakeOffDto
{
    public DateOnly TakenOff { get; set; }
}

public class SaveInspectionDto
{
    public DateOnly Date { get; set; }

    [StringLength(PumpingUnitConsts.MaxNameLength)]
    public string? InspectedBy { get; set; }

    [StringLength(PumpingUnitConsts.MaxNameLength)]
    public string? Company { get; set; }

    public decimal? StrokesPerMinute { get; set; }
    public decimal? StrokeLength { get; set; }
    public RunningMode? Running { get; set; }

    /// <summary>Percent of the time it runs, when on a timer or a controller.</summary>
    public decimal? RunTimePercent { get; set; }

    /// <summary>Twelve, in the order of <see cref="PumpingUnitPart"/>.</summary>
    public List<PartGrade> Grades { get; set; } = new();

    public bool GearOilNeedsChanging { get; set; }

    [StringLength(PumpingUnitConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class InspectionDto : SaveInspectionDto
{
    public Guid Id { get; set; }

    /// <summary>Poor if any part is, else Fair, else Good; empty when nothing was graded.</summary>
    public PartGrade? Worst { get; set; }

    /// <summary>The parts found Poor or Fair, named: "Tail bearing (Poor) · Brake (Fair)".</summary>
    public string Found { get; set; } = "";
}

/// <summary>A speed and stroke someone measured, and when.</summary>
public class MeasuredDto
{
    public DateOnly Date { get; set; }
    public decimal? StrokesPerMinute { get; set; }
    public decimal? StrokeLength { get; set; }
}

public class PumpingUnitDto : PumpingUnitFieldsDto
{
    public Guid Id { get; set; }
    public Guid WellId { get; set; }
    public Guid CompletionId { get; set; }

    /// <summary>What the motor's speed gives through the sheaves and the gearbox; empty unless all four are known.</summary>
    public decimal? ExpectedSpm { get; set; }

    /// <summary>The tenant's interval after the last inspection, or after it was set. Empty once it is taken off.</summary>
    public DateOnly? Due { get; set; }

    public int? DaysOverdue { get; set; }

    /// <summary>Newest first.</summary>
    public List<InspectionDto> Inspections { get; set; } = new();
}

public class CompletionUnitsDto
{
    public Guid CompletionId { get; set; }
    public string CompletionName { get; set; } = null!;

    /// <summary>The unit that stands: the one not taken off.</summary>
    public PumpingUnitDto? Current { get; set; }

    /// <summary>Units that were taken off, newest first.</summary>
    public List<PumpingUnitDto> Earlier { get; set; } = new();

    /// <summary>The completion's latest well test that carries a speed or a stroke.</summary>
    public MeasuredDto? LastTest { get; set; }
}

public class WellPumpingUnitsDto
{
    /// <summary>Every completion of the well, with or without a unit.</summary>
    public List<CompletionUnitsDto> Completions { get; set; } = new();

    public int IntervalMonths { get; set; }
}

/// <summary>What has been typed before, for the fields that are typed.</summary>
public class PumpingUnitSuggestionsDto
{
    public List<string> Makers { get; set; } = new();
    public List<string> Types { get; set; } = new();
    public List<string> MotorMakers { get; set; } = new();
    public List<string> Companies { get; set; } = new();
    public List<string> Inspectors { get; set; } = new();
}

public class PumpingUnitSettingsDto
{
    /// <summary>How many months a unit may go between inspections before it is due: 1 to 60.</summary>
    public int IntervalMonths { get; set; }
}

/// <summary>
/// The pumping units on a well's completions and their inspections. Every answer is the well's whole
/// view, so a screen redraws from what it gets back.
/// </summary>
public interface IPumpingUnitsAppService : IApplicationService
{
    Task<WellPumpingUnitsDto> GetForWellAsync(Guid id);
    Task<WellPumpingUnitsDto> CreateAsync(Guid id, SavePumpingUnitDto input);
    Task<WellPumpingUnitsDto> UpdateAsync(Guid id, SavePumpingUnitDto input);
    Task<WellPumpingUnitsDto> TakeOffAsync(Guid id, TakeOffDto input);
    Task<WellPumpingUnitsDto> DeleteAsync(Guid id);
    Task<WellPumpingUnitsDto> AddInspectionAsync(Guid id, SaveInspectionDto input);
    Task<WellPumpingUnitsDto> UpdateInspectionAsync(Guid id, SaveInspectionDto input);
    Task<WellPumpingUnitsDto> DeleteInspectionAsync(Guid id);

    /// <summary>Names typed on units and inspections of the wells the caller can see.</summary>
    Task<PumpingUnitSuggestionsDto> GetSuggestionsAsync();

    Task<PumpingUnitSettingsDto> GetSettingsAsync();
    Task<PumpingUnitSettingsDto> UpdateSettingsAsync(PumpingUnitSettingsDto input);
}
