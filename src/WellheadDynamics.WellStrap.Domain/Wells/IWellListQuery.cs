using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>
/// What the well list may be narrowed by. The completion filters must all be met by the same completion.
/// <c>OnlyWellIds</c> is what a limited user can see; null is everything.
/// </summary>
public record WellListFilter(
    string? Text = null,
    Guid? OperatorId = null,
    Guid? LeaseId = null,
    Guid? StatusId = null,
    Guid? ClassId = null,
    Guid? LiftTypeId = null,
    Guid? RouteId = null,
    Guid? ForemanId = null,
    string? State = null,
    IReadOnlyCollection<Guid>? OnlyWellIds = null);

public enum WellListSort
{
    LeaseName,
    WellNumber,
    OperatorName,
    ApiNumber,
    County,
    State,
    StatusName
}

/// <summary>One well in the list, with the current state of its first completion.</summary>
public class WellListRow
{
    public Guid Id { get; set; }
    public string LeaseName { get; set; } = null!;
    public string WellNumber { get; set; } = null!;
    public string OperatorName { get; set; } = null!;
    public string? ApiNumber { get; set; }
    public string? County { get; set; }
    public string? State { get; set; }
    public int CompletionCount { get; set; }
    public string? StatusName { get; set; }
    public string? StatusCode { get; set; }
    public string? ClassName { get; set; }
    public string? LiftTypeName { get; set; }
    public string? BatteryName { get; set; }
    public string? RouteName { get; set; }
    public string? ForemanName { get; set; }
}

public interface IWellListQuery
{
    Task<(long total, List<WellListRow> rows)> GetAsync(
        WellListFilter filter, WellListSort sort, bool descending, int skip, int take);
}
