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
/// Creates and changes hole sections, cement jobs, perforations, plugs, formation tops and fluid
/// levels, checking that each belongs to the well it is added through and that what it refers to
/// exists and is active. The caller inserts or updates what is returned.
/// </summary>
public class DownholeManager : DomainService
{
    /// <summary>The time in the tenant's zone.</summary>
    private TenantClock TenantClock => LazyServiceProvider.LazyGetRequiredService<TenantClock>();

    private readonly IRepository<HoleSection, Guid> _holeSections;
    private readonly IRepository<TubularString, Guid> _strings;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<CementTopMethod, Guid> _topMethods;
    private readonly IRepository<PlugType, Guid> _plugTypes;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly IRepository<FormationTop, Guid> _formationTops;
    private readonly IRepository<FluidLevel, Guid> _fluidLevels;

    public DownholeManager(
        IRepository<HoleSection, Guid> holeSections,
        IRepository<TubularString, Guid> strings,
        IRepository<Completion, Guid> completions,
        IRepository<CementTopMethod, Guid> topMethods,
        IRepository<PlugType, Guid> plugTypes,
        IRepository<ListItem, Guid> items,
        IRepository<FormationTop, Guid> formationTops,
        IRepository<FluidLevel, Guid> fluidLevels)
    {
        _holeSections = holeSections;
        _strings = strings;
        _completions = completions;
        _topMethods = topMethods;
        _plugTypes = plugTypes;
        _items = items;
        _formationTops = formationTops;
        _fluidLevels = fluidLevels;
    }

    public DateOnly Today => TenantClock.Today;

    // Hole sections

    public async Task<HoleSection> AddHoleSectionAsync(Well well, Guid wellboreId, decimal top, decimal bottom, decimal diameter)
    {
        CheckWellbore(well, wellboreId);
        var section = new HoleSection(GuidGenerator.Create(), well.Id, wellboreId, top, bottom, diameter, CurrentTenant.Id);
        await CheckHoleOverlapAsync(section);
        return section;
    }

    public async Task ChangeHoleSectionAsync(HoleSection section, decimal top, decimal bottom, decimal diameter)
    {
        section.Set(top, bottom, diameter);
        await CheckHoleOverlapAsync(section);
    }

    private async Task CheckHoleOverlapAsync(HoleSection section)
    {
        var others = await _holeSections.GetListAsync(x => x.WellboreId == section.WellboreId && x.Id != section.Id);
        if (others.Any(x => x.Overlaps(section.Top, section.Bottom)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Hole.Overlap);
        }
    }

    // Cement jobs

    public async Task<CementJob> AddCementJobAsync(
        Well well, Guid wellboreId, Guid? stringId, decimal top, decimal bottom, Guid? topMethodId, DateOnly? jobDate)
    {
        CheckWellbore(well, wellboreId);
        var job = new CementJob(GuidGenerator.Create(), well.Id, wellboreId, top, bottom, CurrentTenant.Id);
        await ApplyAsync(job, stringId, topMethodId, jobDate);
        return job;
    }

    public async Task ChangeCementJobAsync(
        CementJob job, Guid? stringId, decimal top, decimal bottom, Guid? topMethodId, DateOnly? jobDate)
    {
        job.SetDepths(top, bottom);
        await ApplyAsync(job, stringId, topMethodId, jobDate);
    }

    private async Task ApplyAsync(CementJob job, Guid? stringId, Guid? topMethodId, DateOnly? jobDate)
    {
        if (stringId != null && stringId != job.StringId)
        {
            var s = await _strings.FindAsync(stringId.Value, includeDetails: false);
            if (s == null || s.WellboreId != job.WellboreId || s.Kind is not (StringKind.Casing or StringKind.Liner))
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Cement.StringNotCasing);
            }
        }

        if (topMethodId != null && topMethodId != job.TopMethodId)
        {
            var method = await _topMethods.FindAsync(topMethodId.Value);
            CheckReference(method != null, method?.IsActive, "cement-top method");
        }

        job.StringId = stringId;
        job.TopMethodId = topMethodId;
        job.JobDate = DetailRules.NotFuture(jobDate, Today);
    }

    // Perforations

    public async Task<Perforation> AddPerforationAsync(Well well, Guid completionId, PerforationValues values)
    {
        var completion = await GetCompletionAsync(well, completionId);
        return new Perforation(GuidGenerator.Create(), well.Id, completion.WellboreId, completionId, values, Today, CurrentTenant.Id);
    }

    public Task ChangePerforationAsync(Perforation perforation, PerforationValues values)
    {
        perforation.Set(values, Today);
        return Task.CompletedTask;
    }

    // Plugs and junk

    public async Task<Plug> AddPlugAsync(Well well, Guid wellboreId, PlugValues values)
    {
        CheckWellbore(well, wellboreId);
        await CheckPlugTypeAsync(values.PlugTypeId, null);
        return new Plug(GuidGenerator.Create(), well.Id, wellboreId, values, Today, CurrentTenant.Id);
    }

    public async Task ChangePlugAsync(Plug plug, PlugValues values)
    {
        await CheckPlugTypeAsync(values.PlugTypeId, plug.PlugTypeId);
        plug.Set(values, Today);
    }

    private async Task CheckPlugTypeAsync(Guid plugTypeId, Guid? before)
    {
        var type = await _plugTypes.FindAsync(plugTypeId);
        CheckReference(type != null, plugTypeId == before ? true : type?.IsActive, "plug type");
    }

    // Formation tops

    public async Task<FormationTop> AddFormationTopAsync(Well well, Guid wellboreId, Guid formationId, decimal top, decimal? bottom)
    {
        CheckWellbore(well, wellboreId);
        await CheckFormationAsync(wellboreId, formationId, null, null);
        return new FormationTop(GuidGenerator.Create(), well.Id, wellboreId, formationId, top, bottom, CurrentTenant.Id);
    }

    public async Task ChangeFormationTopAsync(FormationTop formationTop, Guid formationId, decimal top, decimal? bottom)
    {
        await CheckFormationAsync(formationTop.WellboreId, formationId, formationTop.Id, formationTop.FormationId);
        formationTop.FormationId = formationId;
        formationTop.SetDepths(top, bottom);
    }

    private async Task CheckFormationAsync(Guid wellboreId, Guid formationId, Guid? exceptId, Guid? before)
    {
        var item = await _items.FindAsync(formationId);
        CheckReference(item != null && item.Kind == ListKind.Formation, formationId == before ? true : item?.IsActive, "formation");
        if (await _formationTops.AnyAsync(x => x.WellboreId == wellboreId && x.FormationId == formationId && x.Id != exceptId))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Formations.Duplicate);
        }
    }

    // Fluid levels

    public async Task<FluidLevel> AddFluidLevelAsync(Well well, Guid completionId, FluidLevelValues values)
    {
        await GetCompletionAsync(well, completionId);
        var level = new FluidLevel(GuidGenerator.Create(), well.Id, completionId, values, Today, CurrentTenant.Id);
        await CheckFluidLevelAsync(level);
        return level;
    }

    public async Task ChangeFluidLevelAsync(FluidLevel level, FluidLevelValues values)
    {
        level.Set(values, Today);
        await CheckFluidLevelAsync(level);
    }

    private async Task CheckFluidLevelAsync(FluidLevel level)
    {
        if (await _fluidLevels.AnyAsync(x =>
                x.CompletionId == level.CompletionId && x.Date == level.Date && x.Kind == level.Kind && x.Id != level.Id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.FluidLevels.Duplicate);
        }
    }

    // Shared checks

    private static void CheckWellbore(Well well, Guid wellboreId)
    {
        if (well.Wellbores.All(x => x.Id != wellboreId))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Detail.NotInThisWell);
        }
    }

    private async Task<Completion> GetCompletionAsync(Well well, Guid completionId)
    {
        var completion = await _completions.FindAsync(completionId, includeDetails: false);
        if (completion == null || completion.WellId != well.Id)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Detail.NotInThisWell);
        }

        return completion;
    }

    private static void CheckReference(bool exists, bool? isActive, string field)
    {
        if (!exists)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Detail.UnknownReference).WithData("Field", field);
        }

        if (isActive == false)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Detail.InactiveReference).WithData("Field", field);
        }
    }
}
