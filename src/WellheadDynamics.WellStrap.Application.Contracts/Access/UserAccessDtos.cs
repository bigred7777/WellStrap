using System;
using System.Collections.Generic;

namespace WellheadDynamics.WellStrap.Access;

/// <summary>Whether a user is limited, and what is assigned to them.</summary>
public class UserAccessDto
{
    public Guid UserId { get; set; }
    public bool IsLimited { get; set; }
    public List<Guid> OperatorIds { get; set; } = new();
    public List<Guid> LeaseIds { get; set; } = new();
    public List<Guid> RouteIds { get; set; } = new();
    public List<Guid> BatteryIds { get; set; } = new();
    public List<Guid> ForemanIds { get; set; } = new();
    public List<Guid> SuperintendentIds { get; set; } = new();
}

/// <summary>A limited user and how many of each kind are assigned to them.</summary>
public class UserAccessSummaryDto
{
    public Guid UserId { get; set; }
    public bool IsLimited { get; set; }
    public int Operators { get; set; }
    public int Leases { get; set; }
    public int Routes { get; set; }
    public int Batteries { get; set; }
    public int Foremen { get; set; }
    public int Superintendents { get; set; }
}

/// <summary>What a selection reaches today.</summary>
public class AccessPreviewDto
{
    public int Wells { get; set; }
    public int Batteries { get; set; }
}

public class AccessNameDto
{
    public AccessKind Kind { get; set; }
    public string Name { get; set; } = null!;
}

/// <summary>The current user's own limit, with names, so the screens can say what they are limited to.</summary>
public class MyAccessDto
{
    public bool IsLimited { get; set; }
    public List<AccessNameDto> Assigned { get; set; } = new();
}
