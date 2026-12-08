using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Gauging;

public record TankValues(
    string Name,
    TankProduct Product,
    decimal BarrelsPerInch,
    decimal? NominalCapacity = null,
    bool UsesStrapTable = false,
    bool IsActive = true,
    int SortOrder = 0,
    string? Comments = null);

/// <summary>A tank of a battery, gauged by the height of what is in it.</summary>
public class Tank : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public Guid BatteryId { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>What the tank holds. An "other" tank is gauged but counts toward no product.</summary>
    public TankProduct Product { get; private set; }

    /// <summary>Barrels, as the tank is sold (210, 300, 400, 500...). For information only.</summary>
    public decimal? NominalCapacity { get; private set; }

    /// <summary>Barrels for each inch of height. Used whenever no strap table is in force.</summary>
    public decimal BarrelsPerInch { get; private set; }

    /// <summary>When true and a strap table is in force on a date, the table gives the barrels.</summary>
    public bool UsesStrapTable { get; private set; }

    /// <summary>An inactive tank is left off new entry sheets.</summary>
    public bool IsActive { get; private set; }

    public int SortOrder { get; private set; }

    public string? Comments { get; private set; }

    protected Tank()
    {
    }

    public Tank(Guid id, Guid batteryId, TankValues values, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        BatteryId = batteryId;
        Apply(values);
    }

    public void Apply(TankValues values)
    {
        // Kept to four places, as the database keeps it, so a volume is the same before and after a reload.
        var barrelsPerInch = Math.Round(values.BarrelsPerInch, 4, MidpointRounding.AwayFromZero);
        if (barrelsPerInch <= 0 || barrelsPerInch > GaugingConsts.MaxBarrelsPerInch)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.InvalidFactor);
        }

        if (values.NominalCapacity > GaugingConsts.MaxVolume)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.OutOfRange).WithData("Field", "Capacity");
        }

        if (values.NominalCapacity < 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.NegativeValue).WithData("Field", "Capacity");
        }

        Name = Check.NotNullOrWhiteSpace(values.Name, nameof(values.Name), GaugingConsts.MaxNameLength).Trim();
        Product = values.Product;
        BarrelsPerInch = barrelsPerInch;
        NominalCapacity = values.NominalCapacity == null ? null : GaugingMath.Round(values.NominalCapacity.Value);
        UsesStrapTable = values.UsesStrapTable;
        IsActive = values.IsActive;
        SortOrder = values.SortOrder;
        Comments = values.Comments.IsNullOrWhiteSpace() ? null : values.Comments!.Trim();
    }
}
