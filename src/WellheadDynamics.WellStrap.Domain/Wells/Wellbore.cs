using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>One hole drilled for a well. A sidetrack is a second wellbore. Depths are in feet.</summary>
public class Wellbore : FullAuditedEntity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public Guid WellId { get; private set; }

    /// <summary>1 for the original hole, then 2, 3 and so on.</summary>
    public int Number { get; private set; }

    public string? Name { get; set; }

    /// <summary>Decimal degrees, WGS 84.</summary>
    public decimal? Latitude { get; private set; }

    public decimal? Longitude { get; private set; }

    public string? Section { get; set; }

    public string? Block { get; set; }

    public string? Survey { get; set; }

    public string? FootageCalls { get; set; }

    public string? GeneralLocation { get; set; }

    public string? DrivingDirections { get; set; }

    public decimal? GroundElevation { get; set; }

    /// <summary>Height of the kelly bushing above ground.</summary>
    public decimal? KellyBushingHeight { get; set; }

    public DepthReference? DepthReference { get; set; }

    public decimal? TotalDepth { get; private set; }

    public decimal? PlugBackDepth { get; private set; }

    public decimal? KickOffPoint { get; set; }

    /// <summary>The day drilling began.</summary>
    public DateOnly? SpudDate { get; set; }

    /// <summary>The day total depth was reached.</summary>
    public DateOnly? TotalDepthDate { get; set; }

    /// <summary>How deep the wellbore is meant to go, in feet of measured depth.</summary>
    public decimal? ProposedDepth { get; set; }

    /// <summary>
    /// The wellbore this one was sidetracked from, at <see cref="KickOffPoint"/>. Set through
    /// <see cref="Well.SetWellboreParent"/>, which keeps it inside the well and free of loops.
    /// </summary>
    public Guid? ParentWellboreId { get; internal set; }

    public decimal? EndOfCurve { get; set; }

    public bool IsHorizontal { get; set; }

    public string? Comments { get; set; }

    protected Wellbore()
    {
    }

    internal Wellbore(Guid id, Guid wellId, int number, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        Number = number;
    }

    public void SetCoordinates(decimal? latitude, decimal? longitude)
    {
        if (latitude.HasValue != longitude.HasValue)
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

    public void SetDepths(decimal? totalDepth, decimal? plugBackDepth)
    {
        if (totalDepth.HasValue && plugBackDepth.HasValue && plugBackDepth > totalDepth)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wells.PlugBackBelowTotalDepth);
        }

        TotalDepth = totalDepth;
        PlugBackDepth = plugBackDepth;
    }
}
