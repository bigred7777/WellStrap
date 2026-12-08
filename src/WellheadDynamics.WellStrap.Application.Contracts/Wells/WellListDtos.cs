using System;
using System.ComponentModel.DataAnnotations;

namespace WellheadDynamics.WellStrap.Wells;

public class WellListInput
{
    /// <summary>Matches lease name, well number, or API number (with or without punctuation).</summary>
    [StringLength(64)]
    public string? Filter { get; set; }

    public Guid? OperatorId { get; set; }
    public Guid? LeaseId { get; set; }
    public Guid? StatusId { get; set; }
    public Guid? ClassId { get; set; }
    public Guid? LiftTypeId { get; set; }
    public Guid? RouteId { get; set; }
    public Guid? ForemanId { get; set; }

    [StringLength(2)]
    public string? State { get; set; }

    /// <summary>
    /// One of leaseName, wellNumber, operatorName, apiNumber, county, state, statusName,
    /// optionally followed by " desc". Defaults to leaseName.
    /// </summary>
    [StringLength(32)]
    public string? Sorting { get; set; }

    [Range(0, int.MaxValue)]
    public int SkipCount { get; set; }

    [Range(1, 100)]
    public int MaxResultCount { get; set; } = 25;
}

/// <summary>One well, with the current state of its first completion.</summary>
public class WellListItemDto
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
