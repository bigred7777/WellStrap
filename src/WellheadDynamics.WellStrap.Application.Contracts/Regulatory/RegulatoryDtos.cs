using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace WellheadDynamics.WellStrap.Regulatory;

public class GetRegulatoryMonthDto
{
    [Range(2000, 2100)]
    public int Year { get; set; }

    [Range(1, 12)]
    public int Month { get; set; }

    public Guid? OperatorId { get; set; }
}

/// <summary>A line's volume under one code, in whole barrels or MCF. No code id is the volume nobody has given a code.</summary>
public class RegulatoryDispositionDto
{
    public DispositionProduct Product { get; set; }
    public Guid? CodeId { get; set; }
    public decimal Meters { get; set; }
    public decimal Tickets { get; set; }
    public decimal Direct { get; set; }
    public decimal Total { get; set; }
}

public class RegulatoryFiguresDto
{
    public decimal OilOpening { get; set; }
    public decimal OilProduction { get; set; }
    public decimal OilDispositions { get; set; }
    public decimal OilNoCode { get; set; }
    public decimal OilClosing { get; set; }
    public decimal GasProduction { get; set; }
    public decimal GasDispositions { get; set; }
    public decimal GasNoCode { get; set; }
}

/// <summary>A month of one regulatory ID on one battery, in whole barrels and MCF.</summary>
public class RegulatoryLineDto : RegulatoryFiguresDto
{
    public LineKind Kind { get; set; }

    /// <summary>The lease's district; "Mixed" when the line's leases differ.</summary>
    public string? District { get; set; }

    public string? RegulatoryId { get; set; }

    /// <summary>The lease or the well the ID is for; "Not allocated" for what nobody was allocated.</summary>
    public string Label { get; set; } = null!;

    /// <summary>The class of the line's completions at the end of the month; "Mixed" when they differ.</summary>
    public string? ClassName { get; set; }

    public Guid BatteryId { get; set; }
    public string BatteryName { get; set; } = null!;
    public string? ComminglePermit { get; set; }
    public List<RegulatoryDispositionDto> Dispositions { get; set; } = new();
}

public class RegulatoryDaysDto
{
    public Guid BatteryId { get; set; }
    public string BatteryName { get; set; } = null!;
    public List<DateOnly> Dates { get; set; } = new();
}

public class RegulatoryNoCodeDto
{
    public Guid BatteryId { get; set; }
    public string BatteryName { get; set; } = null!;
    public DispositionProduct Product { get; set; }
    public DispositionSource Source { get; set; }
    public NoCodeReason Reason { get; set; }

    /// <summary>The meter, the meter type or the ticket disposition that has no code.</summary>
    public string Label { get; set; } = null!;

    public decimal Volume { get; set; }
}

public class RegulatoryNoIdDto
{
    public Guid WellId { get; set; }
    public string WellName { get; set; } = null!;
}

/// <summary>What is not ready. None of it stops the statement.</summary>
public class RegulatoryChecksDto
{
    public List<RegulatoryDaysDto> DaysNotClosed { get; set; } = new();
    public List<RegulatoryNoCodeDto> NoCode { get; set; } = new();
    public List<RegulatoryNoIdDto> NoId { get; set; } = new();
    public List<RegulatoryDaysDto> DaysNotAllocated { get; set; } = new();
}

public class RegulatoryMonthDto
{
    public int Year { get; set; }
    public int Month { get; set; }
    public List<RegulatoryLineDto> Lines { get; set; } = new();

    /// <summary>Each the rounding of the sum, so it can differ by one from the lines added up.</summary>
    public RegulatoryFiguresDto Totals { get; set; } = new();

    public RegulatoryChecksDto Checks { get; set; } = new();

    /// <summary>The caller cannot see every well, or a filter left some out: these are not all the lines.</summary>
    public bool IsPartial { get; set; }

    /// <summary>The active codes and any other the month used, oil first, in their own order.</summary>
    public List<DispositionCodeDto> Codes { get; set; } = new();
}

/// <summary>The monthly statement: what each regulatory ID made and where it went. Needs Reports and Production.</summary>
public interface IRegulatoryAppService : IApplicationService
{
    Task<RegulatoryMonthDto> GetMonthAsync(GetRegulatoryMonthDto input);

    /// <summary>The month as a comma-separated file, a line for each ID and battery and a column for each code.</summary>
    Task<IRemoteStreamContent> GetFileAsync(GetRegulatoryMonthDto input);
}
