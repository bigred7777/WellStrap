using System;
using System.Collections.Generic;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// The downhole records for the demo wells, described by name. Wells are matched by lease name and
/// well number, wellbores and completions by their numbers, and list entries by name or code.
/// </summary>
public record DemoDetailPlan(List<string> Formations, List<DemoWellDetail> Wells);

public record DemoWellDetail(string LeaseName, string WellNumber, List<DemoWellboreDetail> Wellbores);

public record DemoWellboreDetail(
    int Number,
    List<DemoHoleSection> HoleSections,
    List<DemoString> Strings,
    List<DemoCementJob> CementJobs,
    List<DemoPlug> Plugs,
    List<DemoFormationTop> FormationTops,
    List<DemoCompletionDetail> Completions);

public record DemoCompletionDetail(
    int Number,
    List<DemoString> Strings,
    List<DemoPerforation> Perforations,
    List<DemoFluidLevel> FluidLevels);

public record DemoHoleSection(decimal Top, decimal Bottom, decimal Diameter);

/// <summary>A string, named by its type code (SURF, PROD, LINER, TBG, RODS).</summary>
public record DemoString(string TypeCode, DateOnly RunDate, DateOnly? PulledDate, decimal TopDepth, List<DemoComponent> Components);

/// <summary>A component, named by its type within the string's kind.</summary>
public record DemoComponent(
    string TypeName, int Quantity, decimal Length, decimal? OutsideDiameter = null, decimal? InsideDiameter = null,
    decimal? Weight = null, string? Grade = null);

/// <summary>A cement job; <see cref="StringTypeCode"/> names the string of this wellbore it cemented.</summary>
public record DemoCementJob(
    string? StringTypeCode, decimal Top, decimal Bottom, string TopMethod, DateOnly JobDate, List<CementStageValues> Stages);

public record DemoPlug(string TypeName, decimal Top, decimal? Bottom, decimal? Diameter, DateOnly? SetDate, DateOnly? RemovedDate, string? Comments);

public record DemoFormationTop(string Formation, decimal Top);

public record DemoPerforation(decimal Top, decimal Bottom, DateOnly? OpenedDate, DateOnly? ClosedDate, bool IsOpenHole, string? Comments);

public record DemoFluidLevel(DateOnly Date, decimal Depth, FluidLevelKind Kind);
