using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WellheadDynamics.WellStrap.Reports;

public enum ReportGroup
{
    Wells = 1,
    Downhole = 2,
    WellProduction = 3,
    BatteryProduction = 4,
    Injection = 5,
    JobCosts = 6,
    Drilling = 7,
    Regulatory = 8
}

/// <summary>What dates a report asks for.</summary>
public enum ReportDates
{
    /// <summary>None: things as they stand.</summary>
    None = 0,

    /// <summary>One date: things as they stood then.</summary>
    AsOf = 1,

    /// <summary>One day's figures.</summary>
    Day = 2,

    /// <summary>A first and last day, both included.</summary>
    Range = 3,

    /// <summary>A first and last month, both included.</summary>
    MonthRange = 4
}

public enum ColumnType
{
    Text = 0,
    Date = 1,
    Month = 2,
    Integer = 3,
    Number = 4
}

/// <summary>The standard things a report may be narrowed by.</summary>
[Flags]
public enum ReportFilterSet
{
    None = 0,
    Operator = 1,
    Lease = 2,
    Battery = 4,
    Route = 8,
    Foreman = 16,
    Superintendent = 32,
    Wells = Operator | Lease | Battery | Route | Foreman | Superintendent,
    Batteries = Operator | Battery | Route | Foreman | Superintendent
}

public static class ReportConsts
{
    /// <summary>The most rows a report shows on screen.</summary>
    public const int ScreenRows = 2000;

    /// <summary>The most rows a workbook holds.</summary>
    public const int WorkbookRows = 100000;

    /// <summary>The most days a day-by-day report covers.</summary>
    public const int MaxDays = 366;

    /// <summary>The most months a month-by-month report covers.</summary>
    public const int MaxMonths = 60;
}

public class ReportColumnDto
{
    public string Key { get; set; } = null!;
    public string Label { get; set; } = null!;
    public ColumnType Type { get; set; }
    public int Decimals { get; set; }
    public bool Total { get; set; }
}

public class ReportOptionDto
{
    public string Value { get; set; } = null!;
    public string Label { get; set; } = null!;

    /// <summary>The dates the report asks for when this is chosen.</summary>
    public ReportDates Dates { get; set; }
}

/// <summary>A report as the Reports page lists it and as its own screen sets itself up.</summary>
public class ReportInfoDto
{
    public string Key { get; set; } = null!;
    public ReportGroup Group { get; set; }
    public string Title { get; set; } = null!;
    public string Description { get; set; } = null!;
    public ReportDates Dates { get; set; }

    /// <summary>The standard filters it takes: "operator", "lease", "battery", "route", "foreman", "superintendent".</summary>
    public List<string> Filters { get; set; } = new();

    /// <summary>True when it is about one well, which must be chosen.</summary>
    public bool NeedsWell { get; set; }

    /// <summary>What <see cref="RunReportDto.RecordId"/> must name, when the report is about one record of the well: "string".</summary>
    public string? NeedsRecord { get; set; }

    /// <summary>What the choices in <see cref="Options"/> decide, in a few words. Null when there are none.</summary>
    public string? OptionLabel { get; set; }

    public List<ReportOptionDto> Options { get; set; } = new();

    /// <summary>What the rows are grouped by, as a column heading: "Lease", "Battery". Null when they are not grouped.</summary>
    public string? GroupLabel { get; set; }

    public List<ReportColumnDto> Columns { get; set; } = new();
}

public class RunReportDto
{
    [Required]
    [StringLength(64)]
    public string Key { get; set; } = null!;

    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? OperatorId { get; set; }
    public Guid? LeaseId { get; set; }
    public Guid? BatteryId { get; set; }
    public Guid? RouteId { get; set; }
    public Guid? ForemanId { get; set; }
    public Guid? SuperintendentId { get; set; }
    public Guid? WellId { get; set; }
    public Guid? RecordId { get; set; }

    [StringLength(32)]
    public string? Option { get; set; }
}

public class ReportRowDto
{
    public object?[] Cells { get; set; } = Array.Empty<object?>();

    /// <summary>A short remark on the row, such as "est." for an estimated day.</summary>
    public string? Note { get; set; }
}

public class ReportGroupDto
{
    /// <summary>Null when the report is not grouped.</summary>
    public string? Heading { get; set; }

    public List<ReportRowDto> Rows { get; set; } = new();

    /// <summary>One per column; null where the column does not add up. Null when the report has nothing to add up.</summary>
    public object?[]? Subtotals { get; set; }

    /// <summary>How many rows the group has, including any not shown.</summary>
    public int RowCount { get; set; }
}

public class ReportFactDto
{
    public string Label { get; set; } = null!;
    public string? Value { get; set; }
}

public class ReportSectionDto
{
    /// <summary>The heading of the group of rows that is this section.</summary>
    public string Title { get; set; } = null!;

    /// <summary>What to say when the section has no rows; null when it has some.</summary>
    public string? EmptyText { get; set; }
}

/// <summary>
/// For a report that is a sheet about one thing rather than a list: a heading, some facts, and the
/// sections in order. The sections' rows are the report's ordinary groups, found by title.
/// </summary>
public class ReportSheetDto
{
    public string Heading { get; set; } = null!;
    public string? Subheading { get; set; }
    public List<ReportFactDto> Facts { get; set; } = new();
    public List<ReportSectionDto> Sections { get; set; } = new();
}

public class ReportResultDto
{
    public ReportInfoDto Info { get; set; } = null!;
    /// <summary>The moment the report ran, in UTC.</summary>
    public DateTime RanAt { get; set; }

    /// <summary>That moment in the tenant's zone, in words: "Dec 11, 2026 9:12 PM CST".</summary>
    public string RanAtText { get; set; } = "";

    /// <summary>The tenant's zone by IANA name.</summary>
    public string Zone { get; set; } = "";

    /// <summary>The dates the report asked for under the choices made, and the days it covered; null when it takes no dates.</summary>
    public ReportDates Dates { get; set; }

    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    /// <summary>The dates and filters in words: "Dec 1 to Dec 3, 2026 · Route: North Loop".</summary>
    public string FiltersText { get; set; } = "";

    public List<ReportGroupDto> Groups { get; set; } = new();

    /// <summary>Of every row, shown or not.</summary>
    public object?[]? Totals { get; set; }

    public int RowCount { get; set; }
    public int ShownCount { get; set; }
    public bool CutOff { get; set; }

    /// <summary>What a reader has to know to trust the totals: "1 well has no interest entered and is not in the net totals."</summary>
    public List<string> Notes { get; set; } = new();

    /// <summary>Set when the report is a sheet about one thing; the screen and the printer lay it out as one.</summary>
    public ReportSheetDto? Sheet { get; set; }
}

public class ReportChoiceDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
}

/// <summary>What the filters offer: only what the caller can see.</summary>
public class ReportChoicesDto
{
    public List<ReportChoiceDto> Operators { get; set; } = new();
    public List<ReportChoiceDto> Leases { get; set; } = new();
    public List<ReportChoiceDto> Batteries { get; set; } = new();
    public List<ReportChoiceDto> Routes { get; set; } = new();
    public List<ReportChoiceDto> Foremen { get; set; } = new();
    public List<ReportChoiceDto> Superintendents { get; set; } = new();
}
