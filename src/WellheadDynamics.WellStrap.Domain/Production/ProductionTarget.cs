using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Production;

/// <summary>What a target holds: a period and what the completion is expected to make each day of it.</summary>
public record TargetValues(DateOnly From, DateOnly? To, decimal? Oil, decimal? Water, decimal? Gas, string? Comment = null);

/// <summary>
/// What a completion is expected to make per day, gross, from a day until another or until changed.
/// A completion's targets never overlap; the target manager keeps that.
/// </summary>
public class ProductionTarget : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public const decimal MaxFigure = 999_999.99m;

    public Guid? TenantId { get; private set; }

    /// <summary>The completion's well, kept here so a target can be held to a user's access without reading its completion.</summary>
    public Guid WellId { get; private set; }

    public Guid CompletionId { get; private set; }

    /// <summary>The first day it applies.</summary>
    public DateOnly From { get; private set; }

    /// <summary>The last day it applies; null means until changed.</summary>
    public DateOnly? To { get; private set; }

    /// <summary>Barrels a day.</summary>
    public decimal? Oil { get; private set; }

    /// <summary>Barrels a day.</summary>
    public decimal? Water { get; private set; }

    /// <summary>MCF a day.</summary>
    public decimal? Gas { get; private set; }

    public string? Comment { get; private set; }

    protected ProductionTarget()
    {
    }

    public ProductionTarget(Guid id, Guid wellId, Guid completionId, TargetValues values, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        CompletionId = completionId;
        Set(values);
    }

    public bool Covers(DateOnly day) => day >= From && (To == null || day <= To);

    public Volumes Figures => new(Oil, Water, Gas);

    /// <summary>Checks a target's own values: its dates and its figures. Whether it fits among its neighbours is the manager's to say.</summary>
    public static void Check(TargetValues values)
    {
        if (values.To < values.From)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Targets.EndBeforeStart);
        }

        if (values.Oil == null && values.Water == null && values.Gas == null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Targets.NothingGiven);
        }

        foreach (var figure in new[] { values.Oil, values.Water, values.Gas })
        {
            if (figure is < 0 or > MaxFigure)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Targets.OutOfRange);
            }

            // A finer figure is a typing mistake, not something to round.
            if (figure != null && decimal.Round(figure.Value, 2) != figure)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Targets.TooFine);
            }
        }
    }

    internal void Set(TargetValues values)
    {
        Check(values);
        From = values.From;
        To = values.To;
        Oil = values.Oil;
        Water = values.Water;
        Gas = values.Gas;
        var comment = values.Comment?.Trim();
        Comment = string.IsNullOrEmpty(comment) ? null : Volo.Abp.Check.Length(comment, nameof(values.Comment), WellConsts.MaxCommentsLength);
    }

    /// <summary>Ends the target the day before a later one starts.</summary>
    internal void EndBefore(DateOnly nextStart) => To = nextStart.AddDays(-1);
}
