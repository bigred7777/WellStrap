using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Operators;

/// <summary>A tank battery: where the production of its wells is stored, measured and sold from.</summary>
public class Battery : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public Guid OperatorId { get; set; }

    public string Name { get; private set; } = null!;

    public bool IsActive { get; set; }

    /// <summary>The pumper's route this battery is gauged on, when routes are used.</summary>
    public Guid? RouteId { get; set; }

    /// <summary>Entries on or before this date are closed: they change only with the close permission.</summary>
    public DateOnly? ClosedThrough { get; set; }

    public decimal? Latitude { get; private set; }

    public decimal? Longitude { get; private set; }

    /// <summary>The permit under which production of more than one lease is commingled here.</summary>
    public string? ComminglePermit { get; set; }

    public string? Comments { get; set; }

    protected Battery()
    {
    }

    public Battery(Guid id, Guid operatorId, string name, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        OperatorId = operatorId;
        SetName(name);
        IsActive = true;
    }

    public void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), OperatorConsts.MaxNameLength).Trim();
    }

    public bool IsClosedOn(DateOnly date) => ClosedThrough != null && date <= ClosedThrough;

    public void SetLocation(decimal? latitude, decimal? longitude)
    {
        if (latitude == null != (longitude == null))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wells.CoordinatesIncomplete);
        }

        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wells.CoordinatesOutOfRange);
        }

        Latitude = latitude;
        Longitude = longitude;
    }
}
