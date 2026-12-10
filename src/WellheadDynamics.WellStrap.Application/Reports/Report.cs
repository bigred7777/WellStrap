using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace WellheadDynamics.WellStrap.Reports;

/// <param name="PercentOf">
/// For a percentage column: the keys of the two columns it is one as a percentage of the other. Its
/// subtotal and total are then worked out from those columns' sums, never by adding or averaging rows.
/// </param>
public record ReportColumn(
    string Key, string Label, ColumnType Type = ColumnType.Text, int Decimals = 0, bool Total = false, (string Made, string Target)? PercentOf = null);

/// <summary>
/// One line of a report. Every row says which well or battery it is about, so that what a user may see
/// can be checked row by row; a row that is a count of several says so by naming neither, and such a
/// report answers for its own counts.
/// </summary>
public record ReportRow(object?[] Cells, Guid? WellId = null, Guid? BatteryId = null, string? Group = null, string? Note = null);

/// <summary>
/// A report: what it is, what it asks for, and its rows. It reads what is stored and never works a
/// figure out again, so a report cannot disagree with the screen the figure came from. The runner has
/// already checked permissions and dates and narrowed <see cref="ReportContext"/> to what the user may
/// see and asked for; a report starts from there and nowhere else.
/// </summary>
public abstract class Report : ITransientDependency
{
    /// <summary>Lower-case words joined by dashes, unique: "well-list".</summary>
    public abstract string Key { get; }

    public abstract ReportGroup Group { get; }
    public abstract string Title { get; }

    /// <summary>One line for the Reports page.</summary>
    public abstract string Description { get; }

    /// <summary>The permission for what it reports on, beside the Reports permission itself.</summary>
    public abstract string DataPermission { get; }

    public abstract ReportDates Dates { get; }
    public virtual ReportFilterSet Filters => ReportFilterSet.Wells;

    /// <summary>True when it is about one well.</summary>
    public virtual bool NeedsWell => false;

    /// <summary>What record of the well it is about, when it is about one: "string".</summary>
    public virtual string? NeedsRecord => null;

    /// <summary>What <see cref="Options"/> decide, in a few words.</summary>
    public virtual string? OptionLabel => null;

    /// <summary>Its own choice beyond the standard filters; the first is the default.</summary>
    public virtual IReadOnlyList<(string Value, string Label)> Options => Array.Empty<(string, string)>();

    /// <summary>The dates it asks for under the option chosen, when an option changes that.</summary>
    public virtual ReportDates DatesFor(string? option) => Dates;

    /// <summary>What its rows are grouped by, as a column heading; null when they are not grouped.</summary>
    public virtual string? GroupLabel => null;

    /// <summary>True when its rows are counts of several wells or batteries and so name none.</summary>
    public virtual bool IsAggregate => false;

    public abstract IReadOnlyList<ReportColumn> Columns { get; }

    public abstract Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context);
}
