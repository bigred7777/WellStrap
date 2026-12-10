using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.JobCosts;

/// <summary>What a cost line holds, as someone who may edit job costs sets it.</summary>
public record CostValues(Guid ExpenseItemId, decimal Amount, Guid? ServiceCompanyId = null, string? Comment = null);

/// <summary>
/// One cost on one day of a well event's log: what it was for and how much. Kept as its own record,
/// apart from the event, so that reading an event never brings an amount with it.
/// A negative amount is a credit.
/// </summary>
public class EventCost : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    /// <summary>The event's well, kept here so a cost can be held to a user's access without reading its event.</summary>
    public Guid WellId { get; private set; }

    public Guid WellEventId { get; private set; }
    public Guid WellEventDayId { get; private set; }
    public Guid ExpenseItemId { get; private set; }

    /// <summary>Dollars and cents. Never zero.</summary>
    public decimal Amount { get; private set; }

    public Guid? ServiceCompanyId { get; private set; }
    public string? Comment { get; private set; }

    protected EventCost()
    {
    }

    internal EventCost(Guid id, Guid wellId, Guid wellEventId, Guid wellEventDayId, CostValues values, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellEventId = wellEventId;
        WellEventDayId = wellEventDayId;
        Set(values);
    }

    internal void Set(CostValues values)
    {
        ExpenseItemId = values.ExpenseItemId;
        Amount = values.Amount;
        ServiceCompanyId = values.ServiceCompanyId;
        var comment = values.Comment?.Trim();
        Comment = string.IsNullOrEmpty(comment) ? null : Volo.Abp.Check.Length(comment, nameof(values.Comment), Wells.WellConsts.MaxCommentsLength);
    }
}
