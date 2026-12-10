using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Wells;

[Authorize(WellStrapPermissions.Wells.Default)]
public partial class WellDetailAppService : WellStrapAppService, IWellDetailAppService
{
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<TubularString, Guid> _strings;
    private readonly IRepository<HoleSection, Guid> _holeSections;
    private readonly IRepository<CementJob, Guid> _cementJobs;
    private readonly IRepository<Perforation, Guid> _perforations;
    private readonly IRepository<Plug, Guid> _plugs;
    private readonly IRepository<FormationTop, Guid> _formationTops;
    private readonly IRepository<FluidLevel, Guid> _fluidLevels;
    private readonly IRepository<StringType, Guid> _stringTypes;
    private readonly IRepository<ComponentType, Guid> _componentTypes;
    private readonly IRepository<PlugType, Guid> _plugTypes;
    private readonly IRepository<CementTopMethod, Guid> _topMethods;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly StringManager _stringManager;
    private readonly DownholeManager _downhole;

    public WellDetailAppService(
        IRepository<Well, Guid> wells,
        IRepository<Completion, Guid> completions,
        IRepository<TubularString, Guid> strings,
        IRepository<HoleSection, Guid> holeSections,
        IRepository<CementJob, Guid> cementJobs,
        IRepository<Perforation, Guid> perforations,
        IRepository<Plug, Guid> plugs,
        IRepository<FormationTop, Guid> formationTops,
        IRepository<FluidLevel, Guid> fluidLevels,
        IRepository<StringType, Guid> stringTypes,
        IRepository<ComponentType, Guid> componentTypes,
        IRepository<PlugType, Guid> plugTypes,
        IRepository<CementTopMethod, Guid> topMethods,
        IRepository<ListItem, Guid> items,
        StringManager stringManager,
        DownholeManager downhole)
    {
        _wells = wells;
        _completions = completions;
        _strings = strings;
        _holeSections = holeSections;
        _cementJobs = cementJobs;
        _perforations = perforations;
        _plugs = plugs;
        _formationTops = formationTops;
        _fluidLevels = fluidLevels;
        _stringTypes = stringTypes;
        _componentTypes = componentTypes;
        _plugTypes = plugTypes;
        _topMethods = topMethods;
        _items = items;
        _stringManager = stringManager;
        _downhole = downhole;
    }

    public async Task<WellDetailDto> GetAsync(Guid id, DateOnly? asOf = null)
    {
        return await BuildAsync(await Scope.WellAsync(id), asOf);
    }

    // Strings

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> RunStringAsync(Guid id, RunStringDto input)
    {
        var well = await Scope.WellAsync(id);
        var created = await _stringManager.RunAsync(
            well, input.WellboreId, input.CompletionId, input.StringTypeId, input.RunDate, input.TopDepth,
            input.CopyComponentsFromStringId);
        created.Comments = DetailRules.Clean(input.Comments);
        await _strings.InsertAsync(created, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> UpdateStringAsync(Guid id, Guid stringId, UpdateStringDto input)
    {
        var (well, s) = await GetStringAsync(id, stringId);
        await _stringManager.ChangeAsync(s, input.StringTypeId, input.RunDate, input.PulledDate, input.TopDepth);
        s.Comments = DetailRules.Clean(input.Comments);
        await _strings.UpdateAsync(s, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> PullStringAsync(Guid id, Guid stringId, PullStringDto input)
    {
        var (well, s) = await GetStringAsync(id, stringId);
        await _stringManager.PullAsync(s, input.PulledDate);
        await _strings.UpdateAsync(s, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Delete)]
    public async Task<WellDetailDto> DeleteStringAsync(Guid id, Guid stringId)
    {
        var (well, s) = await GetStringAsync(id, stringId);
        // A cement job that named this string keeps its depths and loses the link.
        foreach (var job in await _cementJobs.GetListAsync(x => x.StringId == stringId))
        {
            await _downhole.ChangeCementJobAsync(job, null, job.Top, job.Bottom, job.TopMethodId, job.JobDate);
            await _cementJobs.UpdateAsync(job, autoSave: true);
        }

        await _strings.DeleteAsync(s, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> AddComponentAsync(Guid id, Guid stringId, SaveComponentDto input)
    {
        var (well, s) = await GetStringAsync(id, stringId);
        await _stringManager.AddComponentAsync(s, ToValues(input), input.AtSequence);
        await _strings.UpdateAsync(s, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> UpdateComponentAsync(Guid id, Guid stringId, Guid componentId, SaveComponentDto input)
    {
        var (well, s) = await GetStringAsync(id, stringId);
        await _stringManager.ChangeComponentAsync(s, componentId, ToValues(input));
        await _strings.UpdateAsync(s, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> MoveComponentAsync(Guid id, Guid stringId, Guid componentId, MoveComponentDto input)
    {
        var (well, s) = await GetStringAsync(id, stringId);
        s.MoveComponent(componentId, input.ToSequence);
        await _strings.UpdateAsync(s, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Delete)]
    public async Task<WellDetailDto> DeleteComponentAsync(Guid id, Guid stringId, Guid componentId)
    {
        var (well, s) = await GetStringAsync(id, stringId);
        s.RemoveComponent(componentId);
        await _strings.UpdateAsync(s, autoSave: true);
        return await BuildAsync(well);
    }

    // Hole sections

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> AddHoleSectionAsync(Guid id, SaveHoleSectionDto input)
    {
        var well = await Scope.WellAsync(id);
        var section = await _downhole.AddHoleSectionAsync(well, input.WellboreId, input.Top, input.Bottom, input.Diameter);
        section.Comments = DetailRules.Clean(input.Comments);
        await _holeSections.InsertAsync(section, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> UpdateHoleSectionAsync(Guid id, Guid holeSectionId, SaveHoleSectionDto input)
    {
        var well = await Scope.WellAsync(id);
        var section = Owned(await _holeSections.GetAsync(holeSectionId), x => x.WellId, id);
        await _downhole.ChangeHoleSectionAsync(section, input.Top, input.Bottom, input.Diameter);
        section.Comments = DetailRules.Clean(input.Comments);
        await _holeSections.UpdateAsync(section, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Delete)]
    public async Task<WellDetailDto> DeleteHoleSectionAsync(Guid id, Guid holeSectionId)
    {
        var well = await Scope.WellAsync(id);
        await _holeSections.DeleteAsync(Owned(await _holeSections.GetAsync(holeSectionId), x => x.WellId, id), autoSave: true);
        return await BuildAsync(well);
    }

    // Cement jobs

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> AddCementJobAsync(Guid id, SaveCementJobDto input)
    {
        var well = await Scope.WellAsync(id);
        var job = await _downhole.AddCementJobAsync(
            well, input.WellboreId, input.StringId, input.Top, input.Bottom, input.TopMethodId, input.JobDate);
        job.Comments = DetailRules.Clean(input.Comments);
        job.ReplaceStages(input.Stages.Select(ToValues), GuidGenerator.Create);
        await _cementJobs.InsertAsync(job, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> UpdateCementJobAsync(Guid id, Guid cementJobId, SaveCementJobDto input)
    {
        var well = await Scope.WellAsync(id);
        var job = Owned(await _cementJobs.GetAsync(cementJobId), x => x.WellId, id);
        await _downhole.ChangeCementJobAsync(job, input.StringId, input.Top, input.Bottom, input.TopMethodId, input.JobDate);
        job.Comments = DetailRules.Clean(input.Comments);
        job.ReplaceStages(input.Stages.Select(ToValues), GuidGenerator.Create);
        await _cementJobs.UpdateAsync(job, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Delete)]
    public async Task<WellDetailDto> DeleteCementJobAsync(Guid id, Guid cementJobId)
    {
        var well = await Scope.WellAsync(id);
        await _cementJobs.DeleteAsync(Owned(await _cementJobs.GetAsync(cementJobId), x => x.WellId, id), autoSave: true);
        return await BuildAsync(well);
    }

    // Perforations

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> AddPerforationAsync(Guid id, SavePerforationDto input)
    {
        var well = await Scope.WellAsync(id);
        var perforation = await _downhole.AddPerforationAsync(well, input.CompletionId, ToValues(input));
        await _perforations.InsertAsync(perforation, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> UpdatePerforationAsync(Guid id, Guid perforationId, SavePerforationDto input)
    {
        var well = await Scope.WellAsync(id);
        var perforation = Owned(await _perforations.GetAsync(perforationId), x => x.WellId, id);
        await _downhole.ChangePerforationAsync(perforation, ToValues(input));
        await _perforations.UpdateAsync(perforation, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Delete)]
    public async Task<WellDetailDto> DeletePerforationAsync(Guid id, Guid perforationId)
    {
        var well = await Scope.WellAsync(id);
        await _perforations.DeleteAsync(Owned(await _perforations.GetAsync(perforationId), x => x.WellId, id), autoSave: true);
        return await BuildAsync(well);
    }

    // Plugs and junk

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> AddPlugAsync(Guid id, SavePlugDto input)
    {
        var well = await Scope.WellAsync(id);
        var plug = await _downhole.AddPlugAsync(well, input.WellboreId, ToValues(input));
        await _plugs.InsertAsync(plug, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> UpdatePlugAsync(Guid id, Guid plugId, SavePlugDto input)
    {
        var well = await Scope.WellAsync(id);
        var plug = Owned(await _plugs.GetAsync(plugId), x => x.WellId, id);
        await _downhole.ChangePlugAsync(plug, ToValues(input));
        await _plugs.UpdateAsync(plug, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Delete)]
    public async Task<WellDetailDto> DeletePlugAsync(Guid id, Guid plugId)
    {
        var well = await Scope.WellAsync(id);
        await _plugs.DeleteAsync(Owned(await _plugs.GetAsync(plugId), x => x.WellId, id), autoSave: true);
        return await BuildAsync(well);
    }

    // Formation tops

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> AddFormationTopAsync(Guid id, SaveFormationTopDto input)
    {
        var well = await Scope.WellAsync(id);
        var top = await _downhole.AddFormationTopAsync(well, input.WellboreId, input.FormationId, input.Top, input.Bottom);
        top.Comments = DetailRules.Clean(input.Comments);
        await _formationTops.InsertAsync(top, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> UpdateFormationTopAsync(Guid id, Guid formationTopId, SaveFormationTopDto input)
    {
        var well = await Scope.WellAsync(id);
        var top = Owned(await _formationTops.GetAsync(formationTopId), x => x.WellId, id);
        await _downhole.ChangeFormationTopAsync(top, input.FormationId, input.Top, input.Bottom);
        top.Comments = DetailRules.Clean(input.Comments);
        await _formationTops.UpdateAsync(top, autoSave: true);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Delete)]
    public async Task<WellDetailDto> DeleteFormationTopAsync(Guid id, Guid formationTopId)
    {
        var well = await Scope.WellAsync(id);
        await _formationTops.DeleteAsync(Owned(await _formationTops.GetAsync(formationTopId), x => x.WellId, id), autoSave: true);
        return await BuildAsync(well);
    }

    // Fluid levels. A pumper enters these, so the narrower field entry permission is enough.

    public async Task<WellDetailDto> AddFluidLevelAsync(Guid id, SaveFluidLevelDto input)
    {
        await CheckAnyAsync(WellStrapPermissions.Wells.FieldEntry, WellStrapPermissions.Wells.Edit);
        var well = await Scope.WellAsync(id);
        var level = await _downhole.AddFluidLevelAsync(well, input.CompletionId, ToValues(input));
        await _fluidLevels.InsertAsync(level, autoSave: true);
        return await BuildAsync(well);
    }

    public async Task<WellDetailDto> UpdateFluidLevelAsync(Guid id, Guid fluidLevelId, SaveFluidLevelDto input)
    {
        await CheckAnyAsync(WellStrapPermissions.Wells.FieldEntry, WellStrapPermissions.Wells.Edit);
        var well = await Scope.WellAsync(id);
        var level = Owned(await _fluidLevels.GetAsync(fluidLevelId), x => x.WellId, id);
        await _downhole.ChangeFluidLevelAsync(level, ToValues(input));
        await _fluidLevels.UpdateAsync(level, autoSave: true);
        return await BuildAsync(well);
    }

    public async Task<WellDetailDto> DeleteFluidLevelAsync(Guid id, Guid fluidLevelId)
    {
        await CheckAnyAsync(WellStrapPermissions.Wells.FieldEntry, WellStrapPermissions.Wells.Delete);
        var well = await Scope.WellAsync(id);
        await _fluidLevels.DeleteAsync(Owned(await _fluidLevels.GetAsync(fluidLevelId), x => x.WellId, id), autoSave: true);
        return await BuildAsync(well);
    }

    // Helpers

    private async Task<(Well well, TubularString s)> GetStringAsync(Guid wellId, Guid stringId)
    {
        var well = await Scope.WellAsync(wellId);
        return (well, Owned(await _strings.GetAsync(stringId), x => x.WellId, wellId));
    }

    /// <summary>A record reached through the wrong well is treated as not existing.</summary>
    private static T Owned<T>(T record, Func<T, Guid> wellIdOf, Guid wellId)
        where T : class, IEntity<Guid>
    {
        if (wellIdOf(record) != wellId)
        {
            throw new EntityNotFoundException(typeof(T), record.Id);
        }

        return record;
    }

    private static ComponentValues ToValues(ComponentFieldsDto x) => new(
        x.ComponentTypeId, x.Quantity, x.Length, x.OutsideDiameter, x.InsideDiameter, x.Weight, x.Grade, x.Connection,
        x.Coating, x.Manufacturer, x.Model, x.SerialNumber, x.Comments);

    private static CementStageValues ToValues(CementStageDto x) => new(
        x.Kind, x.Sacks, x.CementClass, x.SlurryWeight, x.Yield, x.Comments);

    private static PerforationValues ToValues(SavePerforationDto x) => new(
        x.Top, x.Bottom, x.OpenedDate, x.ClosedDate, x.IsOpenHole, x.ShotsPerFoot, x.TotalShots, x.HoleDiameter,
        x.GunType, x.Name, x.Comments);

    private static PlugValues ToValues(SavePlugDto x) => new(
        x.PlugTypeId, x.Top, x.Bottom, x.Diameter, x.BlocksWellbore, x.SetDate, x.RemovedDate, x.Comments);

    private static FluidLevelValues ToValues(SaveFluidLevelDto x) => new(x.Date, x.Depth, x.Kind, x.IsStable, x.Comments);
}
