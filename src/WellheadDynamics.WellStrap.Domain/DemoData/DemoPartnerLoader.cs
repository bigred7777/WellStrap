using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Partners;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>Reads the demo wells for the partner and target plan, and writes the plan through the same rules as an entry by hand.</summary>
public class DemoPartnerLoader : DomainService
{
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<CompletionStatus, Guid> _statuses;
    private readonly IRepository<CompletionClass, Guid> _classes;
    private readonly IRepository<WellTest, Guid> _tests;
    private readonly IRepository<Partner, Guid> _partners;
    private readonly IRepository<WellPartner, Guid> _links;
    private readonly IRepository<ProductionTarget, Guid> _targets;
    private readonly TargetManager _targetManager;

    public DemoPartnerLoader(
        IRepository<Well, Guid> wells, IRepository<Lease, Guid> leases, IRepository<Completion, Guid> completions, IRepository<CompletionStatus, Guid> statuses,
        IRepository<CompletionClass, Guid> classes, IRepository<WellTest, Guid> tests, IRepository<Partner, Guid> partners, IRepository<WellPartner, Guid> links,
        IRepository<ProductionTarget, Guid> targets, TargetManager targetManager)
    {
        _wells = wells;
        _leases = leases;
        _completions = completions;
        _statuses = statuses;
        _classes = classes;
        _tests = tests;
        _partners = partners;
        _links = links;
        _targets = targets;
        _targetManager = targetManager;
    }

    /// <summary>True when any of these wells already has a partner or a target.</summary>
    public async Task<bool> AnyAsync(List<Guid> wellIds) =>
        await _links.AnyAsync(x => wellIds.Contains(x.WellId)) || await _targets.AnyAsync(x => wellIds.Contains(x.WellId));

    /// <summary>The wells with their completions, whether each is producing now, and what its latest test says it makes.</summary>
    public async Task<List<DemoPartnerWell>> ReadWellsAsync(List<Guid> wellIds)
    {
        var leases = (await _leases.GetListAsync()).ToDictionary(x => x.Id, x => x.Name);
        var producingStatuses = (await _statuses.GetListAsync(x => x.IsProducing)).Select(x => x.Id).ToHashSet();
        var producingClasses = (await _classes.GetListAsync(x => x.IsProducing)).Select(x => x.Id).ToHashSet();
        var wells = await _wells.GetListAsync(x => wellIds.Contains(x.Id), includeDetails: false);
        var completions = (await _completions.GetListAsync(x => wellIds.Contains(x.WellId), includeDetails: true)).ToLookup(x => x.WellId);
        var completionIds = completions.SelectMany(x => x).Select(x => x.Id).ToList();
        var latest = (await _tests.GetListAsync(x => completionIds.Contains(x.CompletionId)))
            .GroupBy(x => x.CompletionId).ToDictionary(x => x.Key, x => x.OrderByDescending(t => t.Date).First());

        return wells.Select(well => new DemoPartnerWell(
            well.Id, leases.GetValueOrDefault(well.LeaseId, ""), well.WellNumber,
            completions[well.Id].Select(c =>
            {
                var now = c.Current;
                var producing = producingStatuses.Contains(now.StatusId) && now.ClassId != null && producingClasses.Contains(now.ClassId.Value);
                latest.TryGetValue(c.Id, out var test);
                return new DemoTargetCompletion(c.Id, producing, test?.OilRate, test?.WaterRate, test == null || test.GasRate == 0 ? null : test.GasRate);
            }).ToList())).ToList();
    }

    public async Task LoadAsync(DemoPartnerPlan plan)
    {
        // A partner the tenant already has under the same name is used as it is.
        var partners = (await _partners.GetListAsync()).GroupBy(x => x.Name.ToLowerInvariant()).ToDictionary(x => x.Key, x => x.First());
        foreach (var planned in plan.Partners.Where(x => !partners.ContainsKey(x.Name.ToLowerInvariant())))
        {
            var partner = new Partner(GuidGenerator.Create(), planned.Name, CurrentTenant.Id);
            partner.Set(planned.Name, planned.Contact, planned.Phone, planned.Email, planned.Address, "Demo data");
            partners[planned.Name.ToLowerInvariant()] = await _partners.InsertAsync(partner, autoSave: true);
        }

        await _links.InsertManyAsync(
            plan.Links.Select(x => new WellPartner(GuidGenerator.Create(), x.WellId, partners[x.PartnerName.ToLowerInvariant()].Id, x.WorkingInterest, x.Comment, CurrentTenant.Id)).ToList(),
            autoSave: true);

        var ids = plan.Targets.Select(x => x.CompletionId).Distinct().ToList();
        var completions = (await _completions.GetListAsync(x => ids.Contains(x.Id))).ToDictionary(x => x.Id);
        foreach (var target in plan.Targets.OrderBy(x => x.CompletionId).ThenBy(x => x.From))
        {
            await _targetManager.AddAsync(completions[target.CompletionId], new TargetValues(target.From, target.To, target.Oil, target.Water, target.Gas, target.Comment));
        }
    }
}
