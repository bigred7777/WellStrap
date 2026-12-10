using System;
using System.Collections.Generic;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>The well events for the demo wells, described by name. Wells are matched by lease name and well number.</summary>
public record DemoEventPlan(List<DemoEvent> Events);

/// <summary>Reasons and statuses are named as the default lists name them.</summary>
public record DemoEvent(
    string LeaseName, string WellNumber, WellEventCategory Category, string Summary, string? Reason, string? Status,
    DateTime? DownFrom, DateTime? BackOn, DateOnly? WorkStarted, DateOnly? WorkEnded, string? Contractor,
    string? WhatFailed, string? FailureCause, decimal? FailureDepth, string? Comments, List<DemoEventDay> Days);

public record DemoEventDay(DateOnly WorkDate, decimal Hours, string Narrative);
