using System;
using System.Collections.Generic;
using WellheadDynamics.WellStrap.Gauging;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// What the tests plan needs to know of a demo completion: where it is (a completion is numbered within
/// its wellbore), what it is today, and since when.
/// </summary>
/// <param name="Since">When what it is today began.</param>
/// <param name="Producing">
/// The stretches of its history in which it was an active producer, oldest first. Left out, it is taken
/// to have produced from <paramref name="Since"/> on when it is an active producer today.
/// </param>
public record DemoCompletionInfo(
    string LeaseName, string WellNumber, int Wellbore, int Number, bool IsActive, bool Produces, bool Injects, string? ClassCode, string? LiftCode,
    DateOnly Since, IReadOnlyList<DemoPeriod>? Producing = null);

/// <summary>A stretch of days, both ends included.</summary>
public record DemoPeriod(DateOnly From, DateOnly To);

/// <summary>A year of well tests and ninety days of injection readings for the demo completions.</summary>
public record DemoTestPlan(List<DemoCompletionEntries> Completions);

public record DemoCompletionEntries(
    string LeaseName, string WellNumber, int Wellbore, int Number, List<DemoTest> Tests, List<DemoInjectionMeter> Meters);

/// <summary>A test as it would be typed: with hours, what was measured; without, daily rates.</summary>
public record DemoTest(
    DateOnly Date, decimal? Hours, decimal Oil, decimal Water, decimal Gas, decimal? GasInjected, bool UseForAllocation,
    int? TubingPressure, int? CasingPressure, int? LinePressure, string? Choke, decimal? StrokesPerMinute, decimal? StrokeLength,
    string? Comments);

public record DemoInjectionMeter(InjectionProduct Product, List<DemoInjectionReading> Readings);

public record DemoInjectionReading(
    DateOnly Date, decimal Reading, decimal Adjustment, int? TubingPressure, int? CasingPressure, string? Comments);
