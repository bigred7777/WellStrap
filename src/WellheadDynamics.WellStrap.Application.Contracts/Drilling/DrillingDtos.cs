using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Drilling;

/// <summary>A drilling job's page: its daily reports, the points of its depth chart and its bit record.</summary>
public class DrillingJobPageDto
{
    public Guid EventId { get; set; }
    public Guid WellId { get; set; }
    public decimal? ProposedDepth { get; set; }
    public List<DrillingDayRowDto> Days { get; set; } = new();
    public List<DrillBitDto> Bits { get; set; } = new();

    /// <summary>Money: null unless the caller may see job costs.</summary>
    public List<CostByClassDto>? CostsByClass { get; set; }
}

public class DrillingDayRowDto
{
    public Guid DayId { get; set; }

    /// <summary>The day's place among the job's days, by date.</summary>
    public int Number { get; set; }

    public DateOnly Date { get; set; }
    public int DaysFromSpud { get; set; }
    public decimal? Depth { get; set; }

    /// <summary>Depth less the depth of the day before.</summary>
    public decimal? Made { get; set; }

    public string? PresentOperations { get; set; }
    public decimal? MudWeight { get; set; }
    public decimal? Hours { get; set; }

    /// <summary>Money: null unless the caller may see job costs.</summary>
    public decimal? Cost { get; set; }

    /// <summary>Money: null unless the caller may see job costs.</summary>
    public decimal? CostToDate { get; set; }
}

public class CostByClassDto
{
    /// <summary>Null for expense items that have no drilling class.</summary>
    public DrillingClass? Class { get; set; }

    public decimal Amount { get; set; }
}

public class DrillBitDto : EntityDto<Guid>
{
    public int Number { get; set; }
    public decimal? Size { get; set; }
    public string? Make { get; set; }
    public string? Type { get; set; }
    public string? SerialNumber { get; set; }
    public decimal? DepthIn { get; set; }
    public decimal? DepthOut { get; set; }
    public string? Comments { get; set; }

    /// <summary>"2 · 7.875 in PDC": how the bit is named in a picker and on a day.</summary>
    public string Label { get; set; } = null!;

    public decimal Hours { get; set; }
    public decimal Feet { get; set; }
    public decimal? FeetPerHour { get; set; }
    public int RunCount { get; set; }

    /// <summary>Depth out less depth in, less the feet of its runs, when that is not zero.</summary>
    public decimal? Mismatch { get; set; }
}

/// <summary>One daily drilling report.</summary>
public class DrillingDayPageDto
{
    public Guid EventId { get; set; }
    public Guid WellId { get; set; }
    public string WellName { get; set; } = null!;
    public string EventSummary { get; set; } = null!;
    public string? Contractor { get; set; }
    public string? Rig { get; set; }
    public string? Supervisor { get; set; }

    public Guid DayId { get; set; }
    public int Number { get; set; }
    public DateOnly Date { get; set; }
    public Guid? PreviousDayId { get; set; }
    public Guid? NextDayId { get; set; }

    /// <summary>The event day's own hours and summary.</summary>
    public decimal? Hours { get; set; }
    public string? Summary { get; set; }

    public TimeOnly StartTime { get; set; }
    public decimal? Depth { get; set; }
    public decimal? TrueVerticalDepth { get; set; }
    public decimal? Made { get; set; }
    public string? PresentOperations { get; set; }
    public string? MudType { get; set; }
    public decimal? MudWeight { get; set; }
    public decimal? Viscosity { get; set; }
    public decimal? PlasticViscosity { get; set; }
    public decimal? YieldPoint { get; set; }
    public decimal? WaterLoss { get; set; }
    public decimal? Chlorides { get; set; }
    public decimal? Solids { get; set; }
    public string? Comments { get; set; }

    public List<TimeLineDto> Lines { get; set; } = new();

    /// <summary>The hours the time log covers; null when it has no line.</summary>
    public decimal? LogHours { get; set; }

    public List<BitRunDto> Runs { get; set; } = new();

    /// <summary>The job's bits, for choosing one.</summary>
    public List<DrillBitDto> Bits { get; set; } = new();

    /// <summary>Money: null unless the caller may see job costs.</summary>
    public List<DayCostDto>? CostsToday { get; set; }

    /// <summary>Money: null unless the caller may see job costs.</summary>
    public decimal? CostToday { get; set; }

    /// <summary>Money: null unless the caller may see job costs.</summary>
    public decimal? CostToDate { get; set; }
}

public class TimeLineDto : EntityDto<Guid>
{
    public TimeOnly From { get; set; }
    public TimeOnly To { get; set; }

    /// <summary>The line ends on the calendar day after the report's date.</summary>
    public bool IsNextDay { get; set; }

    public decimal Hours { get; set; }
    public Guid OperationId { get; set; }
    public string OperationName { get; set; } = null!;
    public string? Description { get; set; }
    public decimal? Depth { get; set; }
}

public class BitRunDto : EntityDto<Guid>
{
    public Guid BitId { get; set; }
    public int BitNumber { get; set; }
    public string BitLabel { get; set; } = null!;
    public decimal? Hours { get; set; }
    public decimal? Feet { get; set; }
    public decimal? WeightOnBit { get; set; }
    public int? RotaryRpm { get; set; }
    public int? MotorRpm { get; set; }

    /// <summary>The bit's hours and feet through this day.</summary>
    public decimal HoursToDate { get; set; }
    public decimal FeetToDate { get; set; }
}

public class DayCostDto
{
    public string ExpenseItemName { get; set; } = null!;
    public string? ServiceCompanyName { get; set; }
    public string? Comment { get; set; }
    public decimal Amount { get; set; }
}

public class SaveDrillingDayDto
{
    public TimeOnly StartTime { get; set; } = new(6, 0);
    public decimal? Depth { get; set; }
    public decimal? TrueVerticalDepth { get; set; }

    [StringLength(DrillingConsts.MaxPresentOperationsLength)]
    public string? PresentOperations { get; set; }

    [StringLength(DrillingConsts.MaxMudTypeLength)]
    public string? MudType { get; set; }

    public decimal? MudWeight { get; set; }
    public decimal? Viscosity { get; set; }
    public decimal? PlasticViscosity { get; set; }
    public decimal? YieldPoint { get; set; }
    public decimal? WaterLoss { get; set; }
    public decimal? Chlorides { get; set; }
    public decimal? Solids { get; set; }

    [StringLength(DrillingConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class SaveTimeLineDto
{
    /// <summary>The clock time the line ended. At or before the day's start means the next morning.</summary>
    public TimeOnly To { get; set; }

    public Guid OperationId { get; set; }

    [StringLength(DrillingConsts.MaxDescriptionLength)]
    public string? Description { get; set; }

    public decimal? Depth { get; set; }
}

public class SaveBitDto
{
    public int Number { get; set; }
    public decimal? Size { get; set; }

    [StringLength(DrillingConsts.MaxBitTextLength)]
    public string? Make { get; set; }

    [StringLength(DrillingConsts.MaxBitTextLength)]
    public string? Type { get; set; }

    [StringLength(DrillingConsts.MaxBitTextLength)]
    public string? SerialNumber { get; set; }

    public decimal? DepthIn { get; set; }
    public decimal? DepthOut { get; set; }

    [StringLength(DrillingConsts.MaxBitCommentsLength)]
    public string? Comments { get; set; }
}

public class SaveBitRunDto
{
    public Guid BitId { get; set; }
    public decimal? Hours { get; set; }
    public decimal? Feet { get; set; }
    public decimal? WeightOnBit { get; set; }
    public int? RotaryRpm { get; set; }
    public int? MotorRpm { get; set; }
}

/// <summary>
/// A drilling job's daily reports, time logs and bits. Every method's id is the event's, which must be
/// of the Drilling category and on a well the caller can see. Seeing needs Wells; changing needs Edit
/// wells. Cost figures are filled only for a holder of Job costs.
/// </summary>
public interface IDrillingAppService : IApplicationService
{
    Task<DrillingJobPageDto> GetAsync(Guid id);
    Task<DrillingDayPageDto> GetDayAsync(Guid id, Guid dayId);
    Task<DrillingDayPageDto> UpdateDayAsync(Guid id, Guid dayId, SaveDrillingDayDto input);

    /// <summary>The id after "line" is the day's when adding and the line's afterwards.</summary>
    Task<DrillingDayPageDto> AddLineAsync(Guid id, Guid dayId, SaveTimeLineDto input);
    Task<DrillingDayPageDto> UpdateLineAsync(Guid id, Guid lineId, SaveTimeLineDto input);
    Task<DrillingDayPageDto> DeleteLineAsync(Guid id, Guid lineId);

    Task<DrillingJobPageDto> AddBitAsync(Guid id, SaveBitDto input);
    Task<DrillingJobPageDto> UpdateBitAsync(Guid id, Guid bitId, SaveBitDto input);
    Task<DrillingJobPageDto> DeleteBitAsync(Guid id, Guid bitId);

    /// <summary>The id after "run" is the day's when adding and the run's afterwards.</summary>
    Task<DrillingDayPageDto> AddRunAsync(Guid id, Guid dayId, SaveBitRunDto input);
    Task<DrillingDayPageDto> UpdateRunAsync(Guid id, Guid runId, SaveBitRunDto input);
    Task<DrillingDayPageDto> DeleteRunAsync(Guid id, Guid runId);
}
