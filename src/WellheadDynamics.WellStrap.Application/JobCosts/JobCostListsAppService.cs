using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.JobCosts;

[Authorize(WellStrapPermissions.Wells.Default)]
public class JobCostListsAppService : WellStrapAppService, IJobCostListsAppService
{
    private readonly IRepository<ExpenseItem, Guid> _items;
    private readonly IRepository<ServiceCompany, Guid> _companies;
    private readonly IRepository<EventCost, Guid> _costs;

    public JobCostListsAppService(IRepository<ExpenseItem, Guid> items, IRepository<ServiceCompany, Guid> companies, IRepository<EventCost, Guid> costs)
    {
        _costs = costs;
        _items = items;
        _companies = companies;
    }

    public async Task<ListResultDto<ExpenseItemDto>> GetExpenseItemsAsync(bool includeInactive = false)
    {
        var items = await _items.GetListAsync(x => includeInactive || x.IsActive);
        return new ListResultDto<ExpenseItemDto>(items.OrderBy(x => x.SortOrder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(Map).ToList());
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<ExpenseItemDto> CreateExpenseItemAsync(SaveExpenseItemDto input)
    {
        await CheckItemNameAsync(input.Name, null);
        var item = new ExpenseItem(GuidGenerator.Create(), input.Name, input.Code, CurrentTenant.Id) { IsActive = input.IsActive, SortOrder = input.SortOrder, DrillingClass = input.DrillingClass };
        await _items.InsertAsync(item, autoSave: true);
        return Map(item);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<ExpenseItemDto> UpdateExpenseItemAsync(Guid id, SaveExpenseItemDto input)
    {
        var item = await _items.GetAsync(id);
        await CheckItemNameAsync(input.Name, id);
        item.Set(input.Name, input.Code);
        item.IsActive = input.IsActive;
        item.SortOrder = input.SortOrder;
        item.DrillingClass = input.DrillingClass;
        await _items.UpdateAsync(item, autoSave: true);
        return Map(item);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteExpenseItemAsync(Guid id)
    {
        var item = await _items.GetAsync(id);
        if (await _costs.AnyAsync(x => x.ExpenseItemId == id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.InUse);
        }

        await _items.DeleteAsync(item, autoSave: true);
    }

    public async Task<ListResultDto<ServiceCompanyDto>> GetServiceCompaniesAsync(bool includeInactive = false)
    {
        var companies = await _companies.GetListAsync(x => includeInactive || x.IsActive);
        return new ListResultDto<ServiceCompanyDto>(companies.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(Map).ToList());
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<ServiceCompanyDto> CreateServiceCompanyAsync(SaveServiceCompanyDto input)
    {
        await CheckCompanyNameAsync(input.Name, null);
        var company = new ServiceCompany(GuidGenerator.Create(), input.Name, CurrentTenant.Id) { IsActive = input.IsActive };
        company.Set(input.Name, input.ShortName, input.VendorNumber, input.Phone);
        await _companies.InsertAsync(company, autoSave: true);
        return Map(company);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<ServiceCompanyDto> UpdateServiceCompanyAsync(Guid id, SaveServiceCompanyDto input)
    {
        var company = await _companies.GetAsync(id);
        await CheckCompanyNameAsync(input.Name, id);
        company.Set(input.Name, input.ShortName, input.VendorNumber, input.Phone);
        company.IsActive = input.IsActive;
        await _companies.UpdateAsync(company, autoSave: true);
        return Map(company);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteServiceCompanyAsync(Guid id)
    {
        var company = await _companies.GetAsync(id);
        if (await _costs.AnyAsync(x => x.ServiceCompanyId == id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.InUse);
        }

        await _companies.DeleteAsync(company, autoSave: true);
    }

    // A name is taken whatever its capitals. The lists are short, so they are read whole.

    private async Task CheckItemNameAsync(string name, Guid? exceptId)
    {
        var wanted = name.Trim();
        if ((await _items.GetListAsync()).Any(x => x.Id != exceptId && string.Equals(x.Name, wanted, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.DuplicateName).WithData("Name", wanted);
        }
    }

    private async Task CheckCompanyNameAsync(string name, Guid? exceptId)
    {
        var wanted = name.Trim();
        if ((await _companies.GetListAsync()).Any(x => x.Id != exceptId && string.Equals(x.Name, wanted, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.JobCosts.DuplicateName).WithData("Name", wanted);
        }
    }

    private static ExpenseItemDto Map(ExpenseItem x) => new() { Id = x.Id, Name = x.Name, Code = x.Code, IsActive = x.IsActive, SortOrder = x.SortOrder, DrillingClass = x.DrillingClass };

    private static ServiceCompanyDto Map(ServiceCompany x) =>
        new() { Id = x.Id, Name = x.Name, ShortName = x.ShortName, VendorNumber = x.VendorNumber, Phone = x.Phone, IsActive = x.IsActive };
}
