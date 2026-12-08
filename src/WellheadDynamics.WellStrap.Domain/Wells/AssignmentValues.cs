using System;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>Everything about a completion that is dated: its status, class, lift, battery and the people responsible.</summary>
public record AssignmentValues(
    Guid StatusId,
    Guid? ClassId = null,
    Guid? LiftTypeId = null,
    Guid? BatteryId = null,
    Guid? AreaOfficeId = null,
    Guid? SuperintendentId = null,
    Guid? ForemanId = null,
    Guid? EngineerId = null,
    Guid? RouteId = null,
    string? Comments = null);
