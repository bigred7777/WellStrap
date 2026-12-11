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
    public string? RegulatoryDistrict { get; set; }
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

    [StringLength(WellheadDynamics.WellStrap.Regulatory.RegulatoryConsts.MaxDistrictLength)]
    public string? RegulatoryDistrict { get; set; }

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
    public Guid? RouteId { get; set; }
    public string? RouteName { get; set; }
    public DateOnly? ClosedThrough { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? ComminglePermit { get; set; }
    public string? Comments { get; set; }
}

public class SaveBatteryDto
{
    [Required]
    public Guid OperatorId { get; set; }

    [Required]
    [StringLength(OperatorConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    public bool IsActive { get; set; } = true;

    /// <summary>The pumper's route the battery is gauged on, from the routes list.</summary>
    public Guid? RouteId { get; set; }

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    [StringLength(WellheadDynamics.WellStrap.Regulatory.RegulatoryConsts.MaxPermitLength)]
    public string? ComminglePermit { get; set; }

    [StringLength(OperatorConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}
