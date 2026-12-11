using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>A battery with its tanks, their strap tables, and its meters.</summary>
public class BatteryEquipmentDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public Guid OperatorId { get; set; }
    public string OperatorName { get; set; } = null!;
    public Guid? RouteId { get; set; }
    public string? RouteName { get; set; }
    public bool IsActive { get; set; }
    public DateOnly? ClosedThrough { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? ComminglePermit { get; set; }
    public string? Comments { get; set; }
    public List<TankDto> Tanks { get; set; } = new();
    public List<MeterDto> Meters { get; set; } = new();
}

public class TankDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public TankProduct Product { get; set; }
    public decimal? NominalCapacity { get; set; }
    public decimal BarrelsPerInch { get; set; }
    public bool UsesStrapTable { get; set; }
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
    public string? Comments { get; set; }

    /// <summary>Oldest first.</summary>
    public List<StrapTableDto> StrapTables { get; set; } = new();
}

public class SaveTankDto
{
    [Required]
    [StringLength(GaugingConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    public TankProduct Product { get; set; } = TankProduct.Oil;

    public decimal? NominalCapacity { get; set; }

    public decimal BarrelsPerInch { get; set; }

    public bool UsesStrapTable { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }

    [StringLength(GaugingConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}

public class StrapTableDto : EntityDto<Guid>
{
    public DateOnly EffectiveDate { get; set; }
    public List<StrapRowDto> Rows { get; set; } = new();
}

public class StrapRowDto
{
    /// <summary>Inches.</summary>
    public decimal Height { get; set; }

    public decimal Barrels { get; set; }

    public decimal BarrelsPerInch { get; set; }
}

public class SaveStrapTableDto
{
    public DateOnly EffectiveDate { get; set; }

    [Required]
    public List<StrapRowDto> Rows { get; set; } = new();
}

public class MeterDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public MeterProduct Product { get; set; }
    public MeterCounts Counts { get; set; }
    public Guid? MeterTypeId { get; set; }
    public string? MeterTypeName { get; set; }
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
    public string? Comments { get; set; }
}

public class SaveMeterDto
{
    [Required]
    [StringLength(GaugingConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    public MeterProduct Product { get; set; } = MeterProduct.Gas;

    public MeterCounts Counts { get; set; } = MeterCounts.Counted;

    public Guid? MeterTypeId { get; set; }

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }

    [StringLength(GaugingConsts.MaxCommentsLength)]
    public string? Comments { get; set; }
}
