using System;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace WellheadDynamics.WellStrap.Lists;

public class ListItemDto : EntityDto<Guid>
{
    public ListKind Kind { get; set; }
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
    public Guid? OilDispositionCodeId { get; set; }
    public Guid? GasDispositionCodeId { get; set; }
}

public class SaveListItemDto
{
    [Required]
    [EnumDataType(typeof(ListKind))]
    public ListKind Kind { get; set; }

    [Required]
    [StringLength(ListConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }

    /// <summary>Meter types and run ticket dispositions only.</summary>
    public Guid? OilDispositionCodeId { get; set; }

    /// <summary>Meter types only.</summary>
    public Guid? GasDispositionCodeId { get; set; }
}

public abstract class CodedEntryDto : EntityDto<Guid>
{
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
}

public abstract class SaveCodedEntryDto
{
    [Required]
    [StringLength(ListConsts.MaxCodeLength)]
    public string Code { get; set; } = null!;

    [Required]
    [StringLength(ListConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }
}

public class CompletionStatusDto : CodedEntryDto
{
    public bool IsProducing { get; set; }
    public bool IncludeInAllocation { get; set; }
    public bool InjectionReportingRequired { get; set; }

    /// <summary>Whether someone who may only change status may put a well in this status.</summary>
    public bool StatusOnlyMaySet { get; set; }
}

public class SaveCompletionStatusDto : SaveCodedEntryDto
{
    public bool IsProducing { get; set; }
    public bool IncludeInAllocation { get; set; }
    public bool InjectionReportingRequired { get; set; }

    /// <summary>On unless it is sent as off, so a caller that does not know of it changes nothing.</summary>
    public bool StatusOnlyMaySet { get; set; } = true;
}

public class CompletionClassDto : CodedEntryDto
{
    public bool IsProducing { get; set; }
    public bool IsInjection { get; set; }
}

public class SaveCompletionClassDto : SaveCodedEntryDto
{
    public bool IsProducing { get; set; }
    public bool IsInjection { get; set; }
}

public class LiftTypeDto : CodedEntryDto
{
}

public class SaveLiftTypeDto : SaveCodedEntryDto
{
}

public class StringTypeDto : CodedEntryDto
{
    public WellheadDynamics.WellStrap.Wells.StringKind Kind { get; set; }
}

public class SaveStringTypeDto : SaveCodedEntryDto
{
    [Required]
    [EnumDataType(typeof(WellheadDynamics.WellStrap.Wells.StringKind))]
    public WellheadDynamics.WellStrap.Wells.StringKind Kind { get; set; }
}

public class ComponentTypeDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public WellheadDynamics.WellStrap.Wells.StringKind Kind { get; set; }
    public bool IsMainPipe { get; set; }
    public WellheadDynamics.WellStrap.Wells.ComponentSymbol Symbol { get; set; }
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
}

public class SaveComponentTypeDto
{
    [Required]
    [StringLength(ListConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    [Required]
    [EnumDataType(typeof(WellheadDynamics.WellStrap.Wells.StringKind))]
    public WellheadDynamics.WellStrap.Wells.StringKind Kind { get; set; }

    public bool IsMainPipe { get; set; }

    /// <summary>How the schematic draws it. Left out, it is a plain box.</summary>
    [EnumDataType(typeof(WellheadDynamics.WellStrap.Wells.ComponentSymbol))]
    public WellheadDynamics.WellStrap.Wells.ComponentSymbol Symbol { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }
}

/// <summary>An entry of a list that has only a name: plug types and cement-top methods.</summary>
public class SimpleEntryDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
}

public class SaveSimpleEntryDto
{
    [Required]
    [StringLength(ListConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }
}

public class PlugTypeDto : SimpleEntryDto
{
    public WellheadDynamics.WellStrap.Wells.PlugSymbol Symbol { get; set; }
}

public class SavePlugTypeDto : SaveSimpleEntryDto
{
    /// <summary>How the schematic draws it. Left out, it is a plain box.</summary>
    [EnumDataType(typeof(WellheadDynamics.WellStrap.Wells.PlugSymbol))]
    public WellheadDynamics.WellStrap.Wells.PlugSymbol Symbol { get; set; }
}
