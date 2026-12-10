using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Drilling;

/// <summary>What a drilling job says beyond what every event says.</summary>
public record DrillingJobValues(Guid WellboreId, string? Rig = null, string? Supervisor = null, decimal? ProposedDepth = null);

/// <summary>Checks shared by everything a drilling report keeps: a figure's range and how fine it may be.</summary>
public static class DrillingCheck
{
    public static decimal? Figure(decimal? value, string field, decimal max, int decimals)
    {
        if (value == null)
        {
            return null;
        }

        if (value < 0 || value > max)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.OutOfRange)
                .WithData("Field", field).WithData("Min", "0").WithData("Max", max.ToString("#,0.##"));
        }

        if (decimal.Round(value.Value, decimals) != value.Value)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.TooFine).WithData("Field", field).WithData("Decimals", decimals);
        }

        return value;
    }

    public static int? Whole(int? value, string field, int min, int max)
    {
        if (value != null && (value < min || value > max))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.OutOfRange)
                .WithData("Field", field).WithData("Min", min.ToString()).WithData("Max", max.ToString("#,0"));
        }

        return value;
    }

    public static string? Text(string? text, int max)
    {
        var trimmed = text?.Trim();
        return trimmed.IsNullOrEmpty() ? null : Check.Length(trimmed, nameof(text), max);
    }
}

/// <summary>
/// The drilling side of a well event of the Drilling category: which wellbore, which rig, who is in
/// charge and how deep it is meant to go. The rig's contractor is the event's own Contractor.
/// </summary>
public class DrillingJob : Entity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellEventId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellboreId { get; private set; }
    public string? Rig { get; private set; }
    public string? Supervisor { get; private set; }

    /// <summary>Feet, measured depth.</summary>
    public decimal? ProposedDepth { get; private set; }

    protected DrillingJob()
    {
    }

    public DrillingJob(Guid id, Guid wellEventId, Guid wellId, DrillingJobValues values, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellEventId = wellEventId;
        WellId = wellId;
        Set(values);
    }

    /// <summary>Throws what <see cref="Set"/> would, changing nothing.</summary>
    public static void CheckValues(DrillingJobValues values)
    {
        DrillingCheck.Figure(values.ProposedDepth, "Proposed depth", DrillingConsts.MaxDepth, 1);
        DrillingCheck.Text(values.Rig, DrillingConsts.MaxRigLength);
        DrillingCheck.Text(values.Supervisor, DrillingConsts.MaxSupervisorLength);
    }

    public void Set(DrillingJobValues values)
    {
        CheckValues(values);
        WellboreId = values.WellboreId;
        Rig = DrillingCheck.Text(values.Rig, DrillingConsts.MaxRigLength);
        Supervisor = DrillingCheck.Text(values.Supervisor, DrillingConsts.MaxSupervisorLength);
        ProposedDepth = values.ProposedDepth;
    }
}
