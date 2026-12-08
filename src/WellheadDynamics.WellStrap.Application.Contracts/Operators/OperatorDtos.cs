using System;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace WellheadDynamics.WellStrap.Operators;

public class OperatorDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public string? LeaseIdLabel { get; set; }
    public string? WellIdLabel { get; set; }
    public string? AuxId1Label { get; set; }
    public string? AuxId2Label { get; set; }
    public bool IsActive { get; set; }
}

public class SaveOperatorDto
{
    [Required]
    [StringLength(OperatorConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    [StringLength(OperatorConsts.MaxLabelLength)]
    public string? LeaseIdLabel { get; set; }

    [StringLength(OperatorConsts.MaxLabelLength)]
    public string? WellIdLabel { get; set; }

    [StringLength(OperatorConsts.MaxLabelLength)]
    public string? AuxId1Label { get; set; }

    [StringLength(OperatorConsts.MaxLabelLength)]
    public string? AuxId2Label { get; set; }

    public bool IsActive { get; set; } = true;
}

public class LeaseDto : EntityDto<Guid>
{
    public Guid OperatorId { get; set; }
    public string OperatorName { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? OfficialName { get; set; }
    public string? RegulatoryId { get; set; }
    public string? CompanyLeaseId { get; set; }
    public string? Comments { get; set; }
    public int WellCount { get; set; }
}

public class SaveLeaseDto
{
    [Required]
    public Guid OperatorId { get; set; }

    [Required]
    [StringLength(OperatorConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    [StringLength(OperatorConsts.MaxOfficialNameLength)]
    public string? OfficialName { get; set; }

    [StringLength(OperatorConsts.MaxRegulatoryIdLength)]
    public string? RegulatoryId { get; set; }

    [StringLength(OperatorConsts.MaxCompanyIdLength)]
    public string? CompanyLeaseId { get; set; }

    [StringLength(OperatorConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class BatteryDto : EntityDto<Guid>
{
    public Guid OperatorId { get; set; }
    public string OperatorName { get; set; } = null!;
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; }
}

public class SaveBatteryDto
{
    [Required]
    public Guid OperatorId { get; set; }

    [Required]
    [StringLength(OperatorConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    public bool IsActive { get; set; } = true;
}
