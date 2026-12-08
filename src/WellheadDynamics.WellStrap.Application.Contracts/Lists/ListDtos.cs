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
}

public class SaveCompletionStatusDto : SaveCodedEntryDto
{
    public bool IsProducing { get; set; }
    public bool IncludeInAllocation { get; set; }
    public bool InjectionReportingRequired { get; set; }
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
