using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.JobCosts;

/// <summary>
/// What jobs cost. Nothing here answers without the Job costs permission, and everything is inside the
/// caller's access: an event on a well they cannot see is "not found", and an AFE's total counts only
/// the events they can see.
/// </summary>
[Authorize(WellStrapPermissions.Wells.Default)]
[Authorize(WellStrapPermissions.JobCosts.Default)]
public class JobCostsAppService : WellStrapAppService, IJobCostsAppService
{
    private readonly IRepository<WellEvent, Guid> _events;
    private readonly IRepository<EventCost, Guid> _costs;
    private readonly IRepository<ExpenseItem, Guid> _items;
    private readonly IRepository<ServiceCompany, Guid> _companies;
    private readonly JobCostManager _manager;

    public JobCostsAppService(
        IRepository<WellEvent, Guid> events, IRepository<EventCost, Guid> costs, IRepository<ExpenseItem, Guid> items,
        IRepository<ServiceCompany, Guid> companies, JobCostManager manager)
    {
        _events = events;
        _costs = costs;
        _items = items;
        _companies = companies;
        _manager = manager;
    }

    public async Task<EventCostsDto> GetAsync(Guid id) => await CostsAsync(await EventAsync(id));

    public async Task<ListResultDto<EventCostTotalDto>> GetForWellAsync(Guid id)
    {
        var well = await Scope.WellAsync(id);
        var lines = await _costs.GetListAsync(x => x.WellId == well.Id);
        return new ListResultDto<EventCostTotalDto>(lines.GroupBy(x => x.WellEventId)
            .Select(x => new EventCostTotalDto { EventId = x.Key, Total = JobCostTotals.Sum(x.Select(c => c.Amount)), LineCount = x.Count() })
            .ToList());
    }

    [Authorize(WellStrapPermissions.JobCosts.Edit)]
    public async Task<EventCostsDto> AddCostAsync(Guid id, Guid dayId, SaveCostDto input)
    {
        var e = await EventAsync(id);
        await _manager.AddAsync(e, dayId, ToValues(input));
        return await CostsAsync(e);
    }

    [Authorize(WellStrapPermissions.JobCosts.Edit)]
    public async Task<EventCostsDto> UpdateCostAsync(Guid id, Guid costId, SaveCostDto input)
    {
        var e = await EventAsync(id);
        await _manager.UpdateAsync(await LineAsync(e, costId), ToValues(input));
        return await CostsAsync(e);
    }

    [Authorize(WellStrapPermissions.JobCosts.Edit)]
    public async Task<EventCostsDto> DeleteCostAsync(Guid id, Guid costId)
    {
        var e = await EventAsync(id);
        await _manager.DeleteAsync(await LineAsync(e, costId));
        return await CostsAsync(e);
    }

    [Authorize(WellStrapPermissions.JobCosts.Edit)]
    public async Task<EventCostsDto> CopyDayAsync(Guid id, Guid dayId, Guid fromDayId)
    {
        var e = await EventAsync(id);
        await _manager.CopyDayAsync(e, fromDayId, dayId);
        return await CostsAsync(e);
    }

    [Authorize(WellStrapPermissions.JobCosts.Edit)]
    public async Task<EventCostsDto> SetAfeAsync(Guid id, SetAfeDto input)
    {
        var e = await EventAsync(id);
        await _manager.SetAfeAsync(e, input.AfeNumber, input.AfeAmount);
        return await CostsAsync(e);
    }

    private static CostValues ToValues(SaveCostDto x) => new(x.ExpenseItemId, x.Amount, x.ServiceCompanyId, x.Comment);

    /// <summary>The event with its log, if it is on a well the caller can see. Otherwise it is as if it were not there.</summary>
    private async Task<WellEvent> EventAsync(Guid id)
    {
        var e = await _events.FindAsync(id);
        if (e == null || !await Scope.CanSeeWellAsync(e.WellId))
        {
            throw new EntityNotFoundException(typeof(WellEvent), id);
        }

        return e;
    }

    /// <summary>A line of this event. A line of any other event is not found, whatever id was sent.</summary>
    private async Task<EventCost> LineAsync(WellEvent e, Guid costId)
    {
        var line = await _costs.FindAsync(costId);
        if (line == null || line.WellEventId != e.Id)
        {
            throw new EntityNotFoundException(typeof(EventCost), costId);
        }

        return line;
    }

    private async Task<EventCostsDto> CostsAsync(WellEvent e)
    {
        var lines = (await _manager.OfEventAsync(e.Id)).OrderBy(x => x.CreationTime).ThenBy(x => x.Id).ToList();
        var itemIds = lines.Select(x => x.ExpenseItemId).Distinct().ToList();
        var items = (await _items.GetListAsync(x => itemIds.Contains(x.Id))).ToDictionary(x => x.Id);
        var companyIds = lines.Where(x => x.ServiceCompanyId != null).Select(x => x.ServiceCompanyId!.Value).Distinct().ToList();
        var companies = (await _companies.GetListAsync(x => companyIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);

        var spent = JobCostTotals.Sum(lines.Select(x => x.Amount));
        var (remaining, percent) = JobCostTotals.Against(spent, e.AfeAmount);
        return new EventCostsDto
        {
            EventId = e.Id,
            AfeNumber = e.AfeNumber,
            AfeAmount = e.AfeAmount,
            Spent = spent,
            Remaining = remaining,
            PercentSpent = percent,
            Days = e.Days.OrderBy(x => x.WorkDate).ThenBy(x => x.Id).Select(day =>
            {
                var ofDay = lines.Where(x => x.WellEventDayId == day.Id).ToList();
                return new CostDayDto
                {
                    DayId = day.Id, WorkDate = day.WorkDate, Hours = day.Hours, Total = JobCostTotals.Sum(ofDay.Select(x => x.Amount)),
                    Lines = ofDay.Select(x => new CostLineDto
                    {
                        Id = x.Id, ExpenseItemId = x.ExpenseItemId, ExpenseItemName = items[x.ExpenseItemId].Name, ExpenseItemCode = items[x.ExpenseItemId].Code,
                        Amount = x.Amount, ServiceCompanyId = x.ServiceCompanyId,
                        ServiceCompanyName = x.ServiceCompanyId == null ? null : companies.GetValueOrDefault(x.ServiceCompanyId.Value), Comment = x.Comment
                    }).ToList()
                };
            }).ToList(),
            ByExpenseItem = lines.GroupBy(x => x.ExpenseItemId)
                .Select(x => new CostByItemDto { Name = items[x.Key].Name, Code = items[x.Key].Code, Amount = JobCostTotals.Sum(x.Select(c => c.Amount)) })
                .OrderByDescending(x => x.Amount).ThenBy(x => x.Name).ToList(),
            SharedAfe = await SharedAfeAsync(e)
        };
    }

    /// <summary>The AFE across every event carrying its number that the caller can see, when there is more than this one.</summary>
    private async Task<SharedAfeDto?> SharedAfeAsync(WellEvent e)
    {
        var key = JobCostTotals.AfeKey(e.AfeNumber);
        if (key == null)
        {
            return null;
        }

        var visible = await Scope.VisibleWellIdsAsync();
        // Numbers are stored trimmed; the database compares them upper-cased, so that case never splits an AFE.
        var query = (await _events.GetQueryableAsync())
            .Where(x => x.AfeNumber != null && x.AfeNumber.ToUpper() == key && (visible == null || visible.Contains(x.WellId)))
            .Select(x => new { x.Id, x.AfeAmount });
        var sharing = await AsyncExecuter.ToListAsync(query);
        if (sharing.Count < 2)
        {
            return null;
        }

        var ids = sharing.Select(x => x.Id).ToList();
        var amounts = await AsyncExecuter.ToListAsync((await _costs.GetQueryableAsync()).Where(x => ids.Contains(x.WellEventId)).Select(x => x.Amount));
        return new SharedAfeDto
        {
            EventCount = sharing.Count,
            Spent = JobCostTotals.Sum(amounts),
            Budget = JobCostTotals.SharedBudget(sharing.Select(x => x.AfeAmount)),
            OfVisibleOnly = visible != null
        };
    }
}
