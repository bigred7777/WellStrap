using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.JobCosts;

/// <summary>Saves and removes cost lines and an event's AFE, keeping their rules.</summary>
public class JobCostManager : DomainService
{
    private readonly IRepository<EventCost, Guid> _costs;
    private readonly IRepository<WellEvent, Guid> _events;
    private readonly IRepository<ExpenseItem, Guid> _items;
    private readonly IRepository<ServiceCompany, Guid> _companies;

    public JobCostManager(
        IRepository<EventCost, Guid> costs, IRepository<WellEvent, Guid> events, IRepository<ExpenseItem, Guid> items,
        IRepository<ServiceCompany, Guid> companies)
    {
        _costs = costs;
        _events = events;
        _items = items;
        _companies = companies;
    }

    public async Task<EventCost> AddAsync(WellEvent e, Guid dayId, CostValues values)
    {
        CheckDay(e, dayId);
        await CheckAsync(values, null, null);
        return await _costs.InsertAsync(new EventCost(GuidGenerator.Create(), e.WellId, e.Id, dayId, values, CurrentTenant.Id), autoSave: true);
    }

    public async Task UpdateAsync(EventCost cost, CostValues values)
    {
        // Checked before anything is set, so a refused change leaves the line as it was.
        await CheckAsync(values, cost.ExpenseItemId, cost.ServiceCompanyId);
        cost.Set(values);
        await _costs.UpdateAsync(cost, autoSave: true);
    }

    public Task DeleteAsync(EventCost cost) => _costs.DeleteAsync(cost, autoSave: true);

    /// <summary>
    /// Adds a copy of each line of one day to another day of the same event that has none yet: a rig job
    /// repeats most of its lines from day to day. Answers how many lines were added.
    /// </summary>
    public async Task<int> CopyDayAsync(WellEvent e, Guid fromDayId, Guid toDayId)
    {
        CheckDay(e, fromDayId);
        CheckDay(e, toDayId);
        if (fromDayId == toDayId)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.DayNotOfEvent);
        }

        var lines = await _costs.GetListAsync(x => x.WellEventDayId == fromDayId || x.WellEventDayId == toDayId);
        var source = lines.Where(x => x.WellEventDayId == fromDayId).ToList();
        if (source.Count == 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.CopySourceEmpty);
        }

        if (source.Count != lines.Count)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.CopyTargetHasCosts);
        }

        // In the order they were entered. A line whose item or company has since been switched off is copied as it is.
        foreach (var line in source.OrderBy(x => x.CreationTime).ThenBy(x => x.Id))
        {
            await _costs.InsertAsync(
                new EventCost(GuidGenerator.Create(), e.WellId, e.Id, toDayId, new CostValues(line.ExpenseItemId, line.Amount, line.ServiceCompanyId, line.Comment), CurrentTenant.Id),
                autoSave: true);
        }

        return lines.Count;
    }

    /// <summary>The approved budget for the job. No number means no AFE, and the amount goes with it.</summary>
    public async Task SetAfeAsync(WellEvent e, string? number, decimal? amount)
    {
        number = number.IsNullOrWhiteSpace() ? null : Volo.Abp.Check.Length(number!.Trim(), nameof(number), JobCostConsts.MaxAfeNumberLength);
        if (amount != null)
        {
            if (number == null)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.AfeAmountNeedsNumber);
            }

            if (amount <= 0)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.AfeAmountNotPositive);
            }

            CheckAmount(amount.Value);
        }

        e.SetAfe(number, amount);
        await _events.UpdateAsync(e, autoSave: true);
    }

    /// <summary>How the event's cost is budgeted, changed on its own.</summary>
    public async Task SetExpenseClassAsync(WellEvent e, ExpenseClass? expenseClass)
    {
        if (expenseClass != null && !Enum.IsDefined(expenseClass.Value))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.WellEvents.UnknownReference).WithData("Field", "expense class");
        }

        e.SetExpenseClass(expenseClass);
        await _events.UpdateAsync(e, autoSave: true);
    }

    public Task<List<EventCost>> OfEventAsync(Guid eventId) => _costs.GetListAsync(x => x.WellEventId == eventId);

    public Task<int> CountOfDayAsync(Guid dayId) => _costs.CountAsync(x => x.WellEventDayId == dayId);

    /// <summary>Which of these events have any cost line.</summary>
    public async Task<HashSet<Guid>> EventsWithCostsAsync(IReadOnlyCollection<Guid> eventIds)
    {
        if (eventIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var query = (await _costs.GetQueryableAsync()).Where(x => eventIds.Contains(x.WellEventId)).Select(x => x.WellEventId).Distinct();
        return (await AsyncExecuter.ToListAsync(query)).ToHashSet();
    }

    private static void CheckDay(WellEvent e, Guid dayId)
    {
        if (e.Days.All(x => x.Id != dayId))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.DayNotOfEvent);
        }
    }

    private static void CheckAmount(decimal amount)
    {
        if (Math.Abs(amount) > JobCostConsts.MaxAmount)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.AmountOutOfRange);
        }

        // Cents are the smallest thing there is. A finer amount is a typing mistake, not something to round.
        if (decimal.Round(amount, 2) != amount)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.AmountTooFine);
        }
    }

    private async Task CheckAsync(CostValues values, Guid? itemBefore, Guid? companyBefore)
    {
        if (values.Amount == 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.AmountZero);
        }

        CheckAmount(values.Amount);

        var item = await _items.FindAsync(values.ExpenseItemId);
        CheckListed(item != null, item?.IsActive, "expense item", values.ExpenseItemId == itemBefore);
        if (values.ServiceCompanyId != null)
        {
            var company = await _companies.FindAsync(values.ServiceCompanyId.Value);
            CheckListed(company != null, company?.IsActive, "service company", values.ServiceCompanyId == companyBefore);
        }
    }

    /// <summary>A list entry must exist, and be active unless the line already had it.</summary>
    private static void CheckListed(bool exists, bool? isActive, string field, bool unchanged)
    {
        if (!exists)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.UnknownReference).WithData("Field", field);
        }

        if (isActive == false && !unchanged)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.InactiveReference).WithData("Field", field);
        }
    }
}
