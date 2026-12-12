using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>
/// Runs, changes and pulls strings. Only one string of a type may be in the hole at a time for a
/// wellbore (casing, liners) or a completion (tubing, rods); pulling one and running the next on
/// the same day is allowed.
/// </summary>
public class StringManager : DomainService
{
    /// <summary>The time in the tenant's zone.</summary>
    private TenantClock TenantClock => LazyServiceProvider.LazyGetRequiredService<TenantClock>();

    private readonly IRepository<TubularString, Guid> _strings;
    private readonly IRepository<StringType, Guid> _stringTypes;
    private readonly IRepository<ComponentType, Guid> _componentTypes;
    private readonly IRepository<Completion, Guid> _completions;

    public StringManager(
        IRepository<TubularString, Guid> strings,
        IRepository<StringType, Guid> stringTypes,
        IRepository<ComponentType, Guid> componentTypes,
        IRepository<Completion, Guid> completions)
    {
        _strings = strings;
        _stringTypes = stringTypes;
        _componentTypes = componentTypes;
        _completions = completions;
    }

    public DateOnly Today => TenantClock.Today;

    /// <summary>Builds a string, optionally with a copy of another string's components. The caller inserts it.</summary>
    public async Task<TubularString> RunAsync(
        Well well,
        Guid wellboreId,
        Guid? completionId,
        Guid stringTypeId,
        DateOnly runDate,
        decimal topDepth,
        Guid? copyComponentsFromStringId = null)
    {
        well.GetWellbore(wellboreId);
        var type = await GetTypeAsync(stringTypeId, mustBeActive: true);
        await CheckCompletionAsync(wellboreId, completionId);
        DetailRules.NotFuture(runDate, Today);

        var created = new TubularString(
            GuidGenerator.Create(), well.Id, wellboreId, completionId, type.Id, type.Kind, runDate, topDepth, CurrentTenant.Id);
        await CheckOverlapAsync(created);

        if (copyComponentsFromStringId != null)
        {
            var source = await _strings.GetAsync(copyComponentsFromStringId.Value);
            if (source.WellId != well.Id)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Detail.NotInThisWell);
            }

            if (ComponentType.KindFor(source.Kind) != ComponentType.KindFor(created.Kind))
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Strings.KindMismatch);
            }

            foreach (var component in source.Components.OrderBy(x => x.Sequence))
            {
                created.AddComponent(GuidGenerator.Create(), component.ToValues());
            }
        }

        return created;
    }

    public async Task ChangeAsync(TubularString s, Guid stringTypeId, DateOnly runDate, DateOnly? pulledDate, decimal topDepth)
    {
        if (stringTypeId != s.StringTypeId)
        {
            var type = await GetTypeAsync(stringTypeId, mustBeActive: true);
            s.SetType(type.Id, type.Kind);
        }

        DetailRules.NotFuture(runDate, Today);
        DetailRules.NotFuture(pulledDate, Today);
        s.SetDates(runDate, pulledDate);
        s.SetTopDepth(topDepth);
        await CheckOverlapAsync(s);
    }

    public async Task PullAsync(TubularString s, DateOnly pulledDate)
    {
        DetailRules.NotFuture(pulledDate, Today);
        s.SetDates(s.RunDate, pulledDate);
        await CheckOverlapAsync(s);
    }

    public async Task<StringComponent> AddComponentAsync(TubularString s, ComponentValues values, int? atSequence = null)
    {
        await CheckComponentTypeAsync(s, values.ComponentTypeId, mustBeActive: true);
        return s.AddComponent(GuidGenerator.Create(), values, atSequence);
    }

    public async Task ChangeComponentAsync(TubularString s, Guid componentId, ComponentValues values)
    {
        var unchanged = s.GetComponent(componentId).ComponentTypeId == values.ComponentTypeId;
        await CheckComponentTypeAsync(s, values.ComponentTypeId, mustBeActive: !unchanged);
        s.ChangeComponent(componentId, values);
    }

    private async Task<StringType> GetTypeAsync(Guid stringTypeId, bool mustBeActive)
    {
        var type = await _stringTypes.FindAsync(stringTypeId)
                   ?? throw new BusinessException(WellStrapDomainErrorCodes.Detail.UnknownReference).WithData("Field", "string type");
        if (mustBeActive && !type.IsActive)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Detail.InactiveReference).WithData("Field", "string type");
        }

        return type;
    }

    private async Task CheckCompletionAsync(Guid wellboreId, Guid? completionId)
    {
        if (completionId == null)
        {
            return;
        }

        var completion = await _completions.FindAsync(completionId.Value, includeDetails: false);
        if (completion == null || completion.WellboreId != wellboreId)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.CompletionNotInWellbore);
        }
    }

    private async Task CheckComponentTypeAsync(TubularString s, Guid componentTypeId, bool mustBeActive)
    {
        var type = await _componentTypes.FindAsync(componentTypeId)
                   ?? throw new BusinessException(WellStrapDomainErrorCodes.Detail.UnknownReference).WithData("Field", "component type");
        if (type.Kind != ComponentType.KindFor(s.Kind))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.KindMismatch);
        }

        if (mustBeActive && !type.IsActive)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Detail.InactiveReference).WithData("Field", "component type");
        }
    }

    private async Task CheckOverlapAsync(TubularString s)
    {
        var others = await _strings.GetListAsync(
            x => x.Id != s.Id && x.WellboreId == s.WellboreId && x.CompletionId == s.CompletionId && x.StringTypeId == s.StringTypeId,
            includeDetails: false);
        if (others.Any(x => s.OverlapsInTime(x.RunDate, x.PulledDate)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.OverlapsAnotherString);
        }
    }
}
