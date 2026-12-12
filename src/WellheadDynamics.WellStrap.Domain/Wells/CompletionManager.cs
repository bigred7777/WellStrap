using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>
/// Creates completions and records their dated assignments, checking that everything an
/// assignment points at exists in the tenant, is of the right list, and is active.
/// </summary>
public class CompletionManager : DomainService
{
    /// <summary>The time in the tenant's zone.</summary>
    private TenantClock TenantClock => LazyServiceProvider.LazyGetRequiredService<TenantClock>();

    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly IRepository<CompletionStatus, Guid> _statuses;
    private readonly IRepository<CompletionClass, Guid> _classes;
    private readonly IRepository<LiftType, Guid> _liftTypes;
    private readonly IRepository<Battery, Guid> _batteries;

    public CompletionManager(
        IRepository<Completion, Guid> completions,
        IRepository<ListItem, Guid> items,
        IRepository<CompletionStatus, Guid> statuses,
        IRepository<CompletionClass, Guid> classes,
        IRepository<LiftType, Guid> liftTypes,
        IRepository<Battery, Guid> batteries)
    {
        _completions = completions;
        _items = items;
        _statuses = statuses;
        _classes = classes;
        _liftTypes = liftTypes;
        _batteries = batteries;
    }

    public DateOnly Today => TenantClock.Today;

    /// <summary>Builds a completion with its first assignment. The caller inserts it.</summary>
    public async Task<Completion> CreateAsync(
        Well well,
        Guid wellboreId,
        string? name,
        DateOnly effectiveDate,
        AssignmentValues first)
    {
        well.GetWellbore(wellboreId);
        await ValidateAsync(first, null);

        var existing = await _completions.GetListAsync(x => x.WellboreId == wellboreId);
        var number = existing.Count == 0 ? 1 : existing.Max(x => x.Number) + 1;

        var completion = new Completion(GuidGenerator.Create(), well.Id, wellboreId, number, CurrentTenant.Id)
        {
            Name = string.IsNullOrWhiteSpace(name) ? null : name.Trim()
        };
        completion.RecordChange(GuidGenerator.Create(), effectiveDate, first, Today);
        return completion;
    }

    public async Task<CompletionAssignment> RecordChangeAsync(Completion completion, DateOnly effectiveDate, AssignmentValues values)
    {
        await ValidateAsync(values, null);
        return completion.RecordChange(GuidGenerator.Create(), effectiveDate, values, Today);
    }

    /// <summary>A correction may keep an entry that has since been made inactive, but not pick a new inactive one.</summary>
    public async Task CorrectAsync(Completion completion, Guid assignmentId, DateOnly effectiveDate, AssignmentValues values)
    {
        var before = completion.GetAssignment(assignmentId).ToValues();
        await ValidateAsync(values, before);
        completion.CorrectAssignment(assignmentId, effectiveDate, values, Today);
    }

    public async Task SetFieldAsync(Completion completion, Guid? fieldId)
    {
        if (fieldId != completion.FieldId)
        {
            await CheckItemAsync(fieldId, ListKind.Field, "field", completion.FieldId);
        }

        completion.FieldId = fieldId;
    }

    public async Task DeleteAsync(Completion completion)
    {
        await CheckCanDeleteAsync(completion);
        await _completions.DeleteAsync(completion);
    }

    /// <summary>A wellbore keeps at least one completion.</summary>
    public async Task CheckCanDeleteAsync(Completion completion)
    {
        if (await _completions.CountAsync(x => x.WellboreId == completion.WellboreId) <= 1)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Completions.LastCompletion);
        }
    }

    private async Task ValidateAsync(AssignmentValues values, AssignmentValues? before)
    {
        var status = await _statuses.FindAsync(values.StatusId);
        Check(status != null, status?.IsActive, "status", values.StatusId == before?.StatusId);

        if (values.ClassId is { } classId)
        {
            var entity = await _classes.FindAsync(classId);
            Check(entity != null, entity?.IsActive, "class", classId == before?.ClassId);
        }

        if (values.LiftTypeId is { } liftTypeId)
        {
            var entity = await _liftTypes.FindAsync(liftTypeId);
            Check(entity != null, entity?.IsActive, "lift type", liftTypeId == before?.LiftTypeId);
        }

        if (values.BatteryId is { } batteryId)
        {
            var entity = await _batteries.FindAsync(batteryId);
            Check(entity != null, entity?.IsActive, "battery", batteryId == before?.BatteryId);
        }

        await CheckItemAsync(values.AreaOfficeId, ListKind.AreaOffice, "area office", before?.AreaOfficeId);
        await CheckItemAsync(values.SuperintendentId, ListKind.Superintendent, "superintendent", before?.SuperintendentId);
        await CheckItemAsync(values.ForemanId, ListKind.Foreman, "foreman", before?.ForemanId);
        await CheckItemAsync(values.EngineerId, ListKind.Engineer, "engineer", before?.EngineerId);
        await CheckItemAsync(values.RouteId, ListKind.Route, "route", before?.RouteId);
    }

    private async Task CheckItemAsync(Guid? id, ListKind kind, string field, Guid? before)
    {
        if (id == null)
        {
            return;
        }

        var item = await _items.FindAsync(id.Value);
        if (item != null && item.Kind != kind)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Completions.WrongListKind).WithData("Field", field);
        }

        Check(item != null, item?.IsActive, field, id == before);
    }

    private static void Check(bool exists, bool? isActive, string field, bool unchanged)
    {
        if (!exists)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Completions.UnknownReference).WithData("Field", field);
        }

        if (isActive == false && !unchanged)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Completions.InactiveReference).WithData("Field", field);
        }
    }
}
