using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Reads the demo wells' rig jobs and writes their planned costs, through the same rules as a cost
/// entered by hand.
/// </summary>
public class DemoCostLoader : DomainService
{
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<WellEvent, Guid> _events;
    private readonly IRepository<EventCost, Guid> _costs;
    private readonly IRepository<ExpenseItem, Guid> _items;
    private readonly IRepository<ServiceCompany, Guid> _companies;
    private readonly JobCostManager _manager;

    public DemoCostLoader(
        IRepository<Well, Guid> wells, IRepository<Lease, Guid> leases, IRepository<WellEvent, Guid> events, IRepository<EventCost, Guid> costs,
        IRepository<ExpenseItem, Guid> items, IRepository<ServiceCompany, Guid> companies, JobCostManager manager)
    {
        _wells = wells;
        _leases = leases;
        _events = events;
        _costs = costs;
        _items = items;
        _companies = companies;
        _manager = manager;
    }

    /// <summary>True when any of these wells already has a cost line.</summary>
    public Task<bool> AnyCostsAsync(List<Guid> wellIds) => _costs.AnyAsync(x => wellIds.Contains(x.WellId));

    /// <summary>The wells' events that have a daily log of two days or more.</summary>
    public async Task<List<DemoRigJob>> ReadJobsAsync(List<Guid> wellIds)
    {
        var leases = (await _leases.GetListAsync()).ToDictionary(x => x.Id, x => x.Name);
        var wells = (await _wells.GetListAsync(x => wellIds.Contains(x.Id), includeDetails: false)).ToDictionary(x => x.Id);
        return (await _events.GetListAsync(x => wellIds.Contains(x.WellId), includeDetails: true))
            .Where(x => x.Days.Count >= 2)
            .Select(x => new DemoRigJob(
                x.Id, leases.GetValueOrDefault(wells[x.WellId].LeaseId, ""), wells[x.WellId].WellNumber, x.Date, x.Summary,
                x.Days.OrderBy(d => d.WorkDate).Select(d => new DemoRigDay(d.WorkDate, d.Hours)).ToList()))
            .ToList();
    }

    public async Task LoadAsync(DemoCostPlan plan)
    {
        // A company the tenant already has under the same name is used as it is.
        var companies = (await _companies.GetListAsync()).GroupBy(x => x.Name.ToLowerInvariant()).ToDictionary(x => x.Key, x => x.First());
        foreach (var planned in plan.ServiceCompanies.Where(x => !companies.ContainsKey(x.Name.ToLowerInvariant())))
        {
            var company = new ServiceCompany(GuidGenerator.Create(), planned.Name, CurrentTenant.Id);
            company.Set(planned.Name, planned.ShortName, planned.VendorNumber, planned.Phone);
            companies[planned.Name.ToLowerInvariant()] = await _companies.InsertAsync(company, autoSave: true);
        }

        // An item the tenant has renamed, removed or switched off: its lines are left out. So is a company switched off.
        var items = (await _items.GetListAsync(x => x.IsActive)).GroupBy(x => x.Name.ToLowerInvariant()).ToDictionary(x => x.Key, x => x.First().Id);
        Guid? Company(string? name) => name != null && companies.TryGetValue(name.ToLowerInvariant(), out var company) && company.IsActive ? company.Id : null;

        var ids = plan.Jobs.Select(x => x.EventId).ToList();
        var events = (await _events.GetListAsync(x => ids.Contains(x.Id), includeDetails: true)).ToDictionary(x => x.Id);
        foreach (var planned in plan.Jobs)
        {
            if (!events.TryGetValue(planned.EventId, out var e))
            {
                continue;
            }

            await _manager.SetExpenseClassAsync(e, planned.ExpenseClass);
            if (planned.AfeNumber != null)
            {
                await _manager.SetAfeAsync(e, planned.AfeNumber, planned.AfeAmount);
            }

            foreach (var day in planned.Days)
            {
                var logged = e.Days.FirstOrDefault(x => x.WorkDate == day.WorkDate);
                foreach (var line in day.Lines.Where(x => logged != null && items.ContainsKey(x.ExpenseItem.ToLowerInvariant())))
                {
                    await _manager.AddAsync(e, logged!.Id, new CostValues(items[line.ExpenseItem.ToLowerInvariant()], line.Amount, Company(line.ServiceCompany), line.Comment));
                }
            }
        }
    }
}
