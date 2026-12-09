using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace WellheadDynamics.WellStrap.Wells;

// Depths are measured depths in feet; diameters are inches; weights are pounds per foot.

public class WellDetailDto
{
    public Guid WellId { get; set; }

    /// <summary>The date the "in the hole" and "open" flags refer to.</summary>
    public DateOnly AsOf { get; set; }

    public List<WellboreDetailDto> Wellbores { get; set; } = new();

    /// <summary>Things that look wrong but did not stop a save.</summary>
    public List<WellWarningDto> Warnings { get; set; } = new();
}

public class WellWarningDto
{
    public int Kind { get; set; }
    public string RecordType { get; set; } = null!;
    public Guid RecordId { get; set; }
    public Guid WellboreId { get; set; }
    public string Message { get; set; } = null!;

    /// <summary>The tab of the well page the record is on: strings, hole, perforations or plugs.</summary>
    public string Tab { get; set; } = null!;
}

public class WellboreDetailDto
{
    public Guid Id { get; set; }
    public int Number { get; set; }
    public string? Name { get; set; }
    public decimal? TotalDepth { get; set; }
    public decimal? PlugBackDepth { get; set; }

    /// <summary>Where this wellbore leaves the one it was sidetracked from.</summary>
    public decimal? KickOffPoint { get; set; }

    public Guid? ParentWellboreId { get; set; }

    /// <summary>Shown with the depths; never added to or taken from them.</summary>
    public decimal? KellyBushingHeight { get; set; }

    public DepthReference? DepthReference { get; set; }

    /// <summary>Casing and liner strings.</summary>
    public List<StringDto> Strings { get; set; } = new();

    public List<HoleSectionDto> HoleSections { get; set; } = new();
    public List<CementJobDto> CementJobs { get; set; } = new();
    public List<PlugDto> Plugs { get; set; } = new();
    public List<FormationTopDto> FormationTops { get; set; } = new();
    public List<CompletionDetailDto> Completions { get; set; } = new();

    /// <summary>The wellbore's directional surveys, newest first.</summary>
    public List<SurveyDto> Surveys { get; set; } = new();

    /// <summary>The wellbore's path, from its definitive survey. Null when it has none.</summary>
    public WellPathDto? Path { get; set; }

    /// <summary>True vertical depth at total depth, when the wellbore has a path.</summary>
    public double? TotalDepthTvd { get; set; }

    public bool TotalDepthTvdIsProjected { get; set; }
}

public class CompletionDetailDto
{
    public Guid Id { get; set; }
    public int Number { get; set; }
    public string? Name { get; set; }

    /// <summary>Tubing and rod strings.</summary>
    public List<StringDto> Strings { get; set; } = new();

    public List<PerforationDto> Perforations { get; set; } = new();
    public List<FluidLevelDto> FluidLevels { get; set; } = new();
}

// Strings

public class StringDto
{
    public Guid Id { get; set; }
    public Guid WellboreId { get; set; }
    public Guid? CompletionId { get; set; }
    public NamedRef StringType { get; set; } = null!;
    public StringKind Kind { get; set; }
    public DateOnly RunDate { get; set; }
    public DateOnly? PulledDate { get; set; }
    public decimal TopDepth { get; set; }

    /// <summary>Where the string ends. Null until it has a component.</summary>
    public decimal? BottomDepth { get; set; }

    public bool IsInHole { get; set; }
    public string? Comments { get; set; }
    public List<ComponentDto> Components { get; set; } = new();
}

public abstract class ComponentFieldsDto
{
    [Required]
    public Guid ComponentTypeId { get; set; }

    [Range(1, 100000)]
    public int Quantity { get; set; } = 1;

    /// <summary>Total length of the row.</summary>
    [Required]
    public decimal Length { get; set; }

    public decimal? OutsideDiameter { get; set; }
    public decimal? InsideDiameter { get; set; }
    public decimal? Weight { get; set; }

    [StringLength(32)]
    public string? Grade { get; set; }

    [StringLength(32)]
    public string? Connection { get; set; }

    [StringLength(32)]
    public string? Coating { get; set; }

    [StringLength(64)]
    public string? Manufacturer { get; set; }

    [StringLength(64)]
    public string? Model { get; set; }

    [StringLength(64)]
    public string? SerialNumber { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class ComponentDto : ComponentFieldsDto
{
    public Guid Id { get; set; }
    public int Sequence { get; set; }
    public NamedRef ComponentType { get; set; } = null!;
    public bool IsMainPipe { get; set; }

    /// <summary>How the schematic draws it, from the component type.</summary>
    public ComponentSymbol Symbol { get; set; }

    /// <summary>Computed from the string's top depth and the lengths above.</summary>
    public decimal Top { get; set; }

    public decimal Bottom { get; set; }
}

public class SaveComponentDto : ComponentFieldsDto
{
    /// <summary>Where to insert a new component, 1 being the top. Left out, it goes at the bottom. Ignored on update.</summary>
    public int? AtSequence { get; set; }
}

public class MoveComponentDto
{
    [Range(1, 100000)]
    public int ToSequence { get; set; }
}

public class RunStringDto
{
    [Required]
    public Guid WellboreId { get; set; }

    /// <summary>Required for tubing and rods; not allowed for casing and liners.</summary>
    public Guid? CompletionId { get; set; }

    [Required]
    public Guid StringTypeId { get; set; }

    [Required]
    public DateOnly RunDate { get; set; }

    public decimal TopDepth { get; set; }

    /// <summary>Start the new string with a copy of this string's components.</summary>
    public Guid? CopyComponentsFromStringId { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class UpdateStringDto
{
    [Required]
    public Guid StringTypeId { get; set; }

    [Required]
    public DateOnly RunDate { get; set; }

    public DateOnly? PulledDate { get; set; }
    public decimal TopDepth { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class PullStringDto
{
    [Required]
    public DateOnly PulledDate { get; set; }
}

// Hole and cement

public class SaveHoleSectionDto
{
    [Required]
    public Guid WellboreId { get; set; }

    public decimal Top { get; set; }
    public decimal Bottom { get; set; }
    public decimal Diameter { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class HoleSectionDto : SaveHoleSectionDto
{
    public Guid Id { get; set; }
}

public class CementStageDto
{
    public CementStageKind Kind { get; set; } = CementStageKind.Lead;
    public int? Sacks { get; set; }

    [StringLength(16)]
    public string? CementClass { get; set; }

    public decimal? SlurryWeight { get; set; }
    public decimal? Yield { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class SaveCementJobDto
{
    [Required]
    public Guid WellboreId { get; set; }

    /// <summary>The casing or liner string this job cemented.</summary>
    public Guid? StringId { get; set; }

    public decimal Top { get; set; }
    public decimal Bottom { get; set; }
    public Guid? TopMethodId { get; set; }
    public DateOnly? JobDate { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }

    public List<CementStageDto> Stages { get; set; } = new();
}

public class CementJobDto : SaveCementJobDto
{
    public Guid Id { get; set; }
    public NamedRef? String { get; set; }
    public NamedRef? TopMethod { get; set; }
}

// Perforations, plugs, formation tops, fluid levels

public class SavePerforationDto
{
    [Required]
    public Guid CompletionId { get; set; }

    public decimal Top { get; set; }
    public decimal Bottom { get; set; }
    public DateOnly? OpenedDate { get; set; }
    public DateOnly? ClosedDate { get; set; }
    public bool IsOpenHole { get; set; }
    public int? ShotsPerFoot { get; set; }
    public int? TotalShots { get; set; }
    public decimal? HoleDiameter { get; set; }

    [StringLength(32)]
    public string? GunType { get; set; }

    [StringLength(WellConsts.MaxNameLength)]
    public string? Name { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class PerforationDto : SavePerforationDto
{
    /// <summary>True vertical depth of the top and bottom, when the wellbore has a path. Worked out, never stored.</summary>
    public double? TopTvd { get; set; }

    public double? BottomTvd { get; set; }

    /// <summary>Either depth is below the path's last station, so its true vertical depth is a projection.</summary>
    public bool TvdIsProjected { get; set; }

    public Guid Id { get; set; }

    /// <summary>Open on the detail's as-of date.</summary>
    public bool IsOpen { get; set; }
}

public class SavePlugDto
{
    [Required]
    public Guid WellboreId { get; set; }

    [Required]
    public Guid PlugTypeId { get; set; }

    public decimal Top { get; set; }
    public decimal? Bottom { get; set; }
    public decimal? Diameter { get; set; }
    public bool BlocksWellbore { get; set; } = true;
    public DateOnly? SetDate { get; set; }
    public DateOnly? RemovedDate { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class PlugDto : SavePlugDto
{
    /// <summary>True vertical depth of the top and bottom, when the wellbore has a path. Worked out, never stored.</summary>
    public double? TopTvd { get; set; }

    public double? BottomTvd { get; set; }

    /// <summary>Either depth is below the path's last station, so its true vertical depth is a projection.</summary>
    public bool TvdIsProjected { get; set; }

    public Guid Id { get; set; }
    public NamedRef PlugType { get; set; } = null!;

    /// <summary>How the schematic draws it, from the plug type.</summary>
    public PlugSymbol Symbol { get; set; }

    /// <summary>In the hole on the detail's as-of date.</summary>
    public bool IsInHole { get; set; }
}

public class SaveFormationTopDto
{
    [Required]
    public Guid WellboreId { get; set; }

    [Required]
    public Guid FormationId { get; set; }

    public decimal Top { get; set; }
    public decimal? Bottom { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class FormationTopDto : SaveFormationTopDto
{
    /// <summary>True vertical depth of the top and bottom, when the wellbore has a path. Worked out, never stored.</summary>
    public double? TopTvd { get; set; }

    public double? BottomTvd { get; set; }

    /// <summary>Either depth is below the path's last station, so its true vertical depth is a projection.</summary>
    public bool TvdIsProjected { get; set; }

    public Guid Id { get; set; }
    public NamedRef Formation { get; set; } = null!;
}

public class SaveFluidLevelDto
{
    [Required]
    public Guid CompletionId { get; set; }

    [Required]
    public DateOnly Date { get; set; }

    public decimal Depth { get; set; }
    public FluidLevelKind Kind { get; set; } = FluidLevelKind.Producing;
    public bool IsStable { get; set; } = true;

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class FluidLevelDto : SaveFluidLevelDto
{
    public Guid Id { get; set; }
}
