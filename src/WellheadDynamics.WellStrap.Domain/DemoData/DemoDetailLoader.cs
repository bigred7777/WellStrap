using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Writes a demo detail plan onto the current tenant's demo wells, through the same rules real
/// entries go through. Wells are found by lease name and well number; a well the tenant has since
/// removed or renamed is skipped.
/// </summary>
public class DemoDetailLoader : DomainService
{
    public const string DemoComment = "Demo data.";

    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly IRepository<StringType, Guid> _stringTypes;
    private readonly IRepository<ComponentType, Guid> _componentTypes;
    private readonly IRepository<PlugType, Guid> _plugTypes;
    private readonly IRepository<CementTopMethod, Guid> _topMethods;
    private readonly IRepository<TubularString, Guid> _strings;
    private readonly IRepository<HoleSection, Guid> _holeSections;
    private readonly IRepository<CementJob, Guid> _cementJobs;
    private readonly IRepository<Perforation, Guid> _perforations;
    private readonly IRepository<Plug, Guid> _plugs;
    private readonly IRepository<FormationTop, Guid> _formationTops;
    private readonly IRepository<FluidLevel, Guid> _fluidLevels;
    private readonly IRepository<CompletionStatus, Guid> _statuses;
    private readonly IRepository<CompletionClass, Guid> _classes;
    private readonly IRepository<LiftType, Guid> _liftTypes;
    private readonly StringManager _stringManager;
    private readonly DownholeManager _downhole;
    private readonly Volo.Abp.Uow.IUnitOfWorkManager _unitOfWorkManager;
    private readonly ILoadSession _session;

    public DemoDetailLoader(
        IRepository<Lease, Guid> leases,
        IRepository<Well, Guid> wells,
        IRepository<Completion, Guid> completions,
        IRepository<ListItem, Guid> items,
        IRepository<StringType, Guid> stringTypes,
        IRepository<ComponentType, Guid> componentTypes,
        IRepository<PlugType, Guid> plugTypes,
        IRepository<CementTopMethod, Guid> topMethods,
        IRepository<TubularString, Guid> strings,
        IRepository<HoleSection, Guid> holeSections,
        IRepository<CementJob, Guid> cementJobs,
        IRepository<Perforation, Guid> perforations,
        IRepository<Plug, Guid> plugs,
        IRepository<FormationTop, Guid> formationTops,
        IRepository<FluidLevel, Guid> fluidLevels,
        IRepository<CompletionStatus, Guid> statuses,
        IRepository<CompletionClass, Guid> classes,
        IRepository<LiftType, Guid> liftTypes,
        StringManager stringManager,
        DownholeManager downhole,
        Volo.Abp.Uow.IUnitOfWorkManager unitOfWorkManager,
        ILoadSession session)
    {
        _session = session;
        _unitOfWorkManager = unitOfWorkManager;
        _statuses = statuses;
        _classes = classes;
        _liftTypes = liftTypes;
        _leases = leases;
        _wells = wells;
        _completions = completions;
        _items = items;
        _stringTypes = stringTypes;
        _componentTypes = componentTypes;
        _plugTypes = plugTypes;
        _topMethods = topMethods;
        _strings = strings;
        _holeSections = holeSections;
        _cementJobs = cementJobs;
        _perforations = perforations;
        _plugs = plugs;
        _formationTops = formationTops;
        _fluidLevels = fluidLevels;
        _stringManager = stringManager;
        _downhole = downhole;
    }

    /// <summary>The tenant's wells that came from the demo data.</summary>
    public async Task<List<Guid>> GetDemoWellIdsAsync()
    {
        var query = (await _wells.GetQueryableAsync()).Where(x => x.Comments != null && x.Comments.StartsWith(DemoComment)).Select(x => x.Id);
        return await AsyncExecuter.ToListAsync(query);
    }

    /// <summary>True when any of these wells already has a string or a hole section.</summary>
    public async Task<bool> AnyDetailAsync(List<Guid> wellIds)
    {
        return await _strings.AnyAsync(x => wellIds.Contains(x.WellId)) || await _holeSections.AnyAsync(x => wellIds.Contains(x.WellId));
    }

    /// <summary>
    /// The tenant's demo wells as they stand now, in the shape the detail is planned from. Only what
    /// the detail needs is filled in: names and numbers, state, depths, and each completion's history.
    /// </summary>
    public async Task<DemoDataPlan> ReadWellsAsync()
    {
        var ids = await GetDemoWellIdsAsync();
        var leaseNames = (await _leases.GetListAsync()).ToDictionary(x => x.Id, x => x.Name);
        var statuses = (await _statuses.GetListAsync()).ToDictionary(x => x.Id, x => x.Code);
        var classes = (await _classes.GetListAsync()).ToDictionary(x => x.Id, x => x.Code);
        var lifts = (await _liftTypes.GetListAsync()).ToDictionary(x => x.Id, x => x.Code);
        var wells = (await _wells.GetListAsync(x => x.Comments != null && x.Comments.StartsWith(DemoComment), includeDetails: true))
            .Where(x => ids.Contains(x.Id)).ToList();
        var completions = (await _completions.GetListAsync(x => ids.Contains(x.WellId), includeDetails: true)).ToLookup(x => x.WellboreId);

        string? Code(Dictionary<Guid, string> source, Guid? id) => id != null && source.TryGetValue(id.Value, out var code) ? code : null;

        var leases = wells
            .GroupBy(x => x.LeaseId)
            .Select(group => new DemoLease(
                leaseNames[group.Key],
                group.OrderBy(x => x.WellNumber, StringComparer.Ordinal).Select(well => new DemoWell(
                    well.WellNumber, null, well.State ?? "TX", well.County ?? "", null, well.Comments ?? "",
                    well.Wellbores.OrderBy(x => x.Number).Select(bore => new DemoWellbore(
                        bore.Name, null, null, null, null, null, bore.TotalDepth, bore.PlugBackDepth, bore.IsHorizontal,
                        completions[bore.Id].OrderBy(x => x.Number).Select(completion => new DemoCompletion(
                            completion.Name, null, null, null,
                            completion.Assignments.OrderBy(x => x.EffectiveDate).Select(a => new DemoAssignment(
                                a.EffectiveDate, Code(statuses, a.StatusId) ?? "A", Code(classes, a.ClassId), Code(lifts, a.LiftTypeId),
                                null, null, null, null, null, null, null)).ToList())).ToList(),
                        well.Wellbores.FirstOrDefault(x => x.Id == bore.ParentWellboreId)?.Number,
                        bore.KickOffPoint)).ToList())).ToList()))
            .OrderBy(x => x.Name, StringComparer.Ordinal)
            .ToList();

        var none = new List<string>();
        return new DemoDataPlan("", none, none, none, none, none, none, none, none, leases);
    }

    public async Task LoadAsync(DemoDetailPlan plan)
    {
        var tenantId = CurrentTenant.Id;

        var formations = (await _items.GetListAsync(x => x.Kind == ListKind.Formation))
            .ToDictionary(x => x.Name, x => x.Id, StringComparer.OrdinalIgnoreCase);
        var order = 0;
        foreach (var name in plan.Formations)
        {
            order += 10;
            if (!formations.ContainsKey(name))
            {
                var item = new ListItem(GuidGenerator.Create(), ListKind.Formation, name, tenantId) { SortOrder = order };
                await _items.InsertAsync(item);
                formations[name] = item.Id;
            }
        }

        await SaveAsync();

        var stringTypes = (await _stringTypes.GetListAsync()).ToDictionary(
            x => x.Code, x => (x.Id, x.Kind, x.IsActive), StringComparer.OrdinalIgnoreCase);
        var componentTypes = (await _componentTypes.GetListAsync())
            .GroupBy(x => (x.Kind, Name: x.Name.ToUpperInvariant()))
            .ToDictionary(x => x.Key, x => x.First().Id);
        var plugTypes = (await _plugTypes.GetListAsync()).GroupBy(x => x.Name.ToUpperInvariant()).ToDictionary(x => x.Key, x => x.First().Id);
        var topMethods = (await _topMethods.GetListAsync()).GroupBy(x => x.Name.ToUpperInvariant()).ToDictionary(x => x.Key, x => x.First().Id);

        // A tenant that renamed or removed a default entry gets the detail without what needed it.
        var leases = (await _leases.GetListAsync()).GroupBy(x => x.Name).ToDictionary(x => x.Key, x => x.First().Id);

        string? currentLease = null;
        foreach (var planWell in plan.Wells)
        {
            if (currentLease != null && currentLease != planWell.LeaseName)
            {
                // One save per lease: saving after every record makes a 300-well load many times slower.
                // Nothing loaded so far is used again; everything below is read fresh for each well.
                await _session.SaveAndReleaseAsync();
            }

            currentLease = planWell.LeaseName;
            if (!leases.TryGetValue(planWell.LeaseName, out var leaseId))
            {
                continue;
            }

            var found = await _wells.FirstOrDefaultAsync(x => x.LeaseId == leaseId && x.WellNumber == planWell.WellNumber);
            if (found == null || found.Comments?.StartsWith(DemoComment) != true)
            {
                continue;
            }

            var well = await _wells.GetAsync(found.Id, includeDetails: true);
            var completions = await _completions.GetListAsync(x => x.WellId == well.Id);

            foreach (var planBore in planWell.Wellbores)
            {
                var bore = well.Wellbores.OrderBy(x => x.Number).ElementAtOrDefault(planBore.Number - 1);
                if (bore == null)
                {
                    continue;
                }

                foreach (var hole in planBore.HoleSections)
                {
                    await _holeSections.InsertAsync(await _downhole.AddHoleSectionAsync(well, bore.Id, hole.Top, hole.Bottom, hole.Diameter));
                }

                var casing = new Dictionary<string, Guid>();
                foreach (var planString in planBore.Strings.OrderBy(x => x.RunDate))
                {
                    var s = await RunAsync(well, bore.Id, null, planString, stringTypes, componentTypes, casing.ContainsKey(planString.TypeCode));
                    if (s != null)
                    {
                        casing[planString.TypeCode] = s.Id;
                    }
                }

                if (planBore.CementJobs.Count > 0)
                {
                    // Cement jobs look their string up, so the casing has to be in the database first.
                    await SaveAsync();
                }

                foreach (var planJob in planBore.CementJobs)
                {
                    Guid? stringId = planJob.StringTypeCode != null && casing.TryGetValue(planJob.StringTypeCode, out var id) ? id : null;
                    Guid? method = topMethods.TryGetValue(planJob.TopMethod.ToUpperInvariant(), out var methodId) ? methodId : null;
                    var job = await _downhole.AddCementJobAsync(well, bore.Id, stringId, planJob.Top, planJob.Bottom, method, planJob.JobDate);
                    job.ReplaceStages(planJob.Stages, GuidGenerator.Create);
                    await _cementJobs.InsertAsync(job);
                }

                foreach (var planPlug in planBore.Plugs)
                {
                    if (!plugTypes.TryGetValue(planPlug.TypeName.ToUpperInvariant(), out var plugTypeId))
                    {
                        continue;
                    }

                    var values = new PlugValues(plugTypeId, planPlug.Top, planPlug.Bottom, planPlug.Diameter, true, planPlug.SetDate,
                        planPlug.RemovedDate, planPlug.Comments);
                    await _plugs.InsertAsync(await _downhole.AddPlugAsync(well, bore.Id, values));
                }

                foreach (var planTop in planBore.FormationTops)
                {
                    await _formationTops.InsertAsync(
                        await _downhole.AddFormationTopAsync(well, bore.Id, formations[planTop.Formation], planTop.Top, null));
                }

                var boreCompletions = completions.Where(x => x.WellboreId == bore.Id).OrderBy(x => x.Number).ToList();
                foreach (var planCompletion in planBore.Completions)
                {
                    var completion = boreCompletions.ElementAtOrDefault(planCompletion.Number - 1);
                    if (completion == null)
                    {
                        continue;
                    }

                    var run = new HashSet<string>();
                    foreach (var planString in planCompletion.Strings.OrderBy(x => x.RunDate))
                    {
                        await RunAsync(well, bore.Id, completion.Id, planString, stringTypes, componentTypes, !run.Add(planString.TypeCode));
                    }

                    foreach (var p in planCompletion.Perforations)
                    {
                        var values = new PerforationValues(p.Top, p.Bottom, p.OpenedDate, p.ClosedDate, p.IsOpenHole) { Comments = p.Comments };
                        await _perforations.InsertAsync(await _downhole.AddPerforationAsync(well, completion.Id, values));
                    }

                    foreach (var level in planCompletion.FluidLevels)
                    {
                        await _fluidLevels.InsertAsync(
                            await _downhole.AddFluidLevelAsync(well, completion.Id, new FluidLevelValues(level.Date, level.Depth, level.Kind)));
                    }
                }
            }
        }
    }

    private Task SaveAsync() => _unitOfWorkManager.Current!.SaveChangesAsync();

    /// <summary>
    /// Runs one planned string. <paramref name="saveFirst"/> is set when an earlier string of the same
    /// type was run for the same owner, because the overlap check reads the earlier one from the database.
    /// </summary>
    private async Task<TubularString?> RunAsync(
        Well well,
        Guid wellboreId,
        Guid? completionId,
        DemoString plan,
        Dictionary<string, (Guid Id, StringKind Kind, bool IsActive)> stringTypes,
        Dictionary<(StringKind Kind, string Name), Guid> componentTypes,
        bool saveFirst)
    {
        if (!stringTypes.TryGetValue(plan.TypeCode, out var type) || !type.IsActive)
        {
            return null;
        }

        if (saveFirst)
        {
            await SaveAsync();
        }

        var s = await _stringManager.RunAsync(well, wellboreId, completionId, type.Id, plan.RunDate, plan.TopDepth);
        var kind = ComponentType.KindFor(type.Kind);
        foreach (var c in plan.Components)
        {
            if (componentTypes.TryGetValue((kind, c.TypeName.ToUpperInvariant()), out var componentTypeId))
            {
                await _stringManager.AddComponentAsync(
                    s, new ComponentValues(componentTypeId, c.Quantity, c.Length, c.OutsideDiameter, c.InsideDiameter, c.Weight, c.Grade));
            }
        }

        if (plan.PulledDate != null)
        {
            await _stringManager.PullAsync(s, plan.PulledDate.Value);
        }

        await _strings.InsertAsync(s);
        return s;
    }
}
