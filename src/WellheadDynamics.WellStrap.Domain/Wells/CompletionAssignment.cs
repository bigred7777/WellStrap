using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>
/// The state of a completion from an effective date onwards.
/// The entry with the latest effective date is the completion's current state.
/// </summary>
public class CompletionAssignment : AuditedEntity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public Guid CompletionId { get; private set; }

    public DateOnly EffectiveDate { get; private set; }

    public Guid StatusId { get; private set; }

    public Guid? ClassId { get; private set; }

    public Guid? LiftTypeId { get; private set; }

    public Guid? BatteryId { get; private set; }

    public Guid? AreaOfficeId { get; private set; }

    public Guid? SuperintendentId { get; private set; }

    public Guid? ForemanId { get; private set; }

    public Guid? EngineerId { get; private set; }

    public Guid? RouteId { get; private set; }

    public string? Comments { get; private set; }

    protected CompletionAssignment()
    {
    }

    internal CompletionAssignment(Guid id, Guid completionId, DateOnly effectiveDate, AssignmentValues values, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        CompletionId = completionId;
        Set(effectiveDate, values);
    }

    internal void Set(DateOnly effectiveDate, AssignmentValues values)
    {
        EffectiveDate = effectiveDate;
        StatusId = values.StatusId;
        ClassId = values.ClassId;
        LiftTypeId = values.LiftTypeId;
        BatteryId = values.BatteryId;
        AreaOfficeId = values.AreaOfficeId;
        SuperintendentId = values.SuperintendentId;
        ForemanId = values.ForemanId;
        EngineerId = values.EngineerId;
        RouteId = values.RouteId;
        Comments = string.IsNullOrWhiteSpace(values.Comments) ? null : values.Comments.Trim();
    }

    public AssignmentValues ToValues() => new(
        StatusId, ClassId, LiftTypeId, BatteryId, AreaOfficeId, SuperintendentId, ForemanId, EngineerId, RouteId, Comments);
}
