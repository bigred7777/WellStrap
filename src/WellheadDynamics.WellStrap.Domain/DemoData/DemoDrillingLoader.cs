using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Drilling;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>Reads the demo wells for the drilling plan, and writes the plan through the same rules as an entry by hand.</summary>
public class DemoDrillingLoader : DomainService
{
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<DrillingJob, Guid> _jobs;
    private readonly IRepository<DrillingOperation, Guid> _operations;
    private readonly IRepository<ExpenseItem, Guid> _items;
    private readonly IRepository<ServiceCompany, Guid> _companies;
    private readonly WellEventManager _events;
    private readonly DrillingManager _drilling;
    private readonly JobCostManager _costs;

    public DemoDrillingLoader(
        IRepository<Well, Guid> wells, IRepository<Lease, Guid> leases, IRepository<Completion, Guid> completions, IRepository<DrillingJob, Guid> jobs,
        IRepository<DrillingOperation, Guid> operations, IRepository<ExpenseItem, Guid> items, IRepository<ServiceCompany, Guid> companies,
        WellEventManager events, DrillingManager drilling, JobCostManager costs)
    {
        _wells = wells;
        _leases = leases;
        _completions = completions;
        _jobs = jobs;
        _operations = operations;
        _items = items;
        _companies = companies;
        _events = events;
        _drilling = drilling;
        _costs = costs;
    }

    /// <summary>True when any of these wells already has a drilling job.</summary>
    public Task<bool> AnyAsync(List<Guid> wellIds) => _jobs.AnyAsync(x => wellIds.Contains(x.WellId));

    /// <summary>The wells with their first wellbore and the earliest date any completion of theirs has a status from.</summary>
    public async Task<List<DemoDrillingWell>> ReadWellsAsync(List<Guid> wellIds)
    {
        var leases = (await _leases.GetListAsync()).ToDictionary(x => x.Id, x => x.Name);
        var wells = await _wells.GetListAsync(x => wellIds.Contains(x.Id), includeDetails: true);
        var first = (await _completions.GetListAsync(x => wellIds.Contains(x.WellId), includeDetails: true))
            .GroupBy(x => x.WellId).ToDictionary(x => x.Key, x => x.SelectMany(c => c.Assignments).Min(a => a.EffectiveDate));
        return wells.Where(x => x.Wellbores.Count > 0 && first.ContainsKey(x.Id)).Select(well =>
        {
            var bore = well.Wellbores.OrderBy(x => x.Number).First();
            return new DemoDrillingWell(well.Id, bore.Id, leases.GetValueOrDefault(well.LeaseId, ""), well.WellNumber, bore.TotalDepth, well.Wellbores.Count, first[well.Id]);
        }).ToList();
    }

    /// <summary>
    /// Writes the jobs. Costs and an AFE are written only for a tenant that keeps expense items: the items
    /// the plan names are added when missing, and given their drilling class when they have none.
    /// </summary>
    public async Task LoadAsync(DemoDrillingPlan plan)
    {
        if (plan.Jobs.Count == 0)
        {
            return;
        }

        var operations = (await _operations.GetListAsync()).GroupBy(x => x.Name.ToLowerInvariant()).ToDictionary(x => x.Key, x => x.First());
        foreach (var name in DemoDrillingPlanBuilder.Operations.Where(x => !operations.ContainsKey(x.ToLowerInvariant())))
        {
            // A tenant that removed a default operation gets it back, inactive ones are made usable again below.
            operations[name.ToLowerInvariant()] = await _operations.InsertAsync(new DrillingOperation(GuidGenerator.Create(), name, null, CurrentTenant.Id), autoSave: true);
        }

        foreach (var operation in operations.Values.Where(x => !x.IsActive && DemoDrillingPlanBuilder.Operations.Contains(x.Name, StringComparer.OrdinalIgnoreCase)))
        {
            operation.IsActive = true;
            await _operations.UpdateAsync(operation, autoSave: true);
        }

        var items = await ItemsAsync();
        var wellIds = plan.Jobs.Select(x => x.WellId).ToList();
        var wells = (await _wells.GetListAsync(x => wellIds.Contains(x.Id), includeDetails: true)).ToDictionary(x => x.Id);
        foreach (var planned in plan.Jobs)
        {
            var well = wells[planned.WellId];
            var job = await _events.CreateAsync(well, new WellEventValues(
                WellEventCategory.Drilling, planned.Summary, WorkStarted: planned.Days.First().Date, WorkEnded: planned.Days.Last().Date, Contractor: planned.Contractor,
                Comments: "Demo data", Drilling: new DrillingJobValues(planned.WellboreId, planned.Rig, planned.Supervisor, planned.ProposedDepth)));

            var bits = new Dictionary<int, Guid>();
            foreach (var bit in planned.Bits)
            {
                bits[bit.Number] = (await _drilling.SetBitAsync(job, null, new BitValues(bit.Number, bit.Size, bit.Make, bit.Type, bit.SerialNumber, bit.DepthIn, bit.DepthOut))).Id;
            }

            Guid? contractor = items == null ? null : await CompanyAsync(planned.Contractor);
            foreach (var day in planned.Days)
            {
                var dayId = (await _events.SetDayAsync(job, null, day.Date, null, day.Summary)).Id;
                await _drilling.SetDayAsync(job, dayId, new DrillingDayValues(
                    DrillingDay.DefaultStart, day.Depth, day.Depth, day.PresentOperations, day.MudType, day.MudWeight, day.Viscosity));
                foreach (var line in day.Lines)
                {
                    await _drilling.SetLineAsync(job, dayId, null, new TimeLineValues(line.To, operations[line.Operation.ToLowerInvariant()].Id, line.Description, line.Depth));
                }

                foreach (var run in day.Runs)
                {
                    await _drilling.SetRunAsync(job, dayId, null, new BitRunValues(bits[run.BitNumber], run.Hours, run.Feet, run.WeightOnBit, run.RotaryRpm));
                }

                foreach (var cost in day.Costs.Where(x => items != null && items.ContainsKey(x.Item.ToLowerInvariant())))
                {
                    await _costs.AddAsync(job, dayId, new CostValues(items![cost.Item.ToLowerInvariant()], cost.Amount, cost.FromContractor ? contractor : null));
                }
            }

            if (items != null)
            {
                await _costs.SetAfeAsync(job, planned.AfeNumber, planned.AfeAmount);
            }

            var bore = well.Wellbores.First(x => x.Id == planned.WellboreId);
            bore.SpudDate = planned.Spud;
            bore.TotalDepthDate = planned.TotalDepthDate;
            bore.ProposedDepth = planned.ProposedDepth;
            await _wells.UpdateAsync(well, autoSave: true);
        }
    }

    /// <summary>The ids of the active expense items the plan names, by lower-case name; null for a tenant that keeps none.</summary>
    private async Task<Dictionary<string, Guid>?> ItemsAsync()
    {
        var existing = await _items.GetListAsync();
        if (existing.Count == 0)
        {
            return null;
        }

        var byName = existing.GroupBy(x => x.Name.ToLowerInvariant()).ToDictionary(x => x.Key, x => x.First());
        var order = existing.Max(x => x.SortOrder);
        foreach (var (name, drillingClass) in DemoDrillingPlanBuilder.ExpenseItems)
        {
            if (!byName.TryGetValue(name.ToLowerInvariant(), out var item))
            {
                order += 10;
                item = await _items.InsertAsync(new ExpenseItem(GuidGenerator.Create(), name, null, CurrentTenant.Id) { SortOrder = order, DrillingClass = drillingClass }, autoSave: true);
                byName[name.ToLowerInvariant()] = item;
            }
            else if (item.DrillingClass == null)
            {
                item.DrillingClass = drillingClass;
                await _items.UpdateAsync(item, autoSave: true);
            }
        }

        // An item the tenant has made inactive is left alone, and the plan's lines for it are left out.
        return DemoDrillingPlanBuilder.ExpenseItems.Select(x => byName[x.Name.ToLowerInvariant()]).Where(x => x.IsActive).ToDictionary(x => x.Name.ToLowerInvariant(), x => x.Id);
    }

    private async Task<Guid> CompanyAsync(string name)
    {
        var company = (await _companies.GetListAsync()).FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
        if (company == null)
        {
            company = await _companies.InsertAsync(new ServiceCompany(GuidGenerator.Create(), name, CurrentTenant.Id), autoSave: true);
        }
        else if (!company.IsActive)
        {
            company.IsActive = true;
            await _companies.UpdateAsync(company, autoSave: true);
        }

        return company.Id;
    }
}
