using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.JobCosts;

public class ExpenseItemDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public string? Code { get; set; }
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
    public WellheadDynamics.WellStrap.Drilling.DrillingClass? DrillingClass { get; set; }
}

public class SaveExpenseItemDto
{
    [Required]
    [StringLength(JobCostConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    [StringLength(JobCostConsts.MaxCodeLength)]
    public string? Code { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    [EnumDataType(typeof(WellheadDynamics.WellStrap.Drilling.DrillingClass))]
    public WellheadDynamics.WellStrap.Drilling.DrillingClass? DrillingClass { get; set; }
}

public class ServiceCompanyDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public string? ShortName { get; set; }
    public string? VendorNumber { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; }
}

public class SaveServiceCompanyDto
{
    [Required]
    [StringLength(JobCostConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    [StringLength(JobCostConsts.MaxShortLength)]
    public string? ShortName { get; set; }

    [StringLength(JobCostConsts.MaxShortLength)]
    public string? VendorNumber { get; set; }

    [StringLength(JobCostConsts.MaxShortLength)]
    public string? Phone { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>The two lists job costs choose from. Anyone who can see wells may read them; keeping them needs Setup.</summary>
public interface IJobCostListsAppService : IApplicationService
{
    Task<ListResultDto<ExpenseItemDto>> GetExpenseItemsAsync(bool includeInactive = false);
    Task<ExpenseItemDto> CreateExpenseItemAsync(SaveExpenseItemDto input);
    Task<ExpenseItemDto> UpdateExpenseItemAsync(Guid id, SaveExpenseItemDto input);
    Task DeleteExpenseItemAsync(Guid id);

    Task<ListResultDto<ServiceCompanyDto>> GetServiceCompaniesAsync(bool includeInactive = false);
    Task<ServiceCompanyDto> CreateServiceCompanyAsync(SaveServiceCompanyDto input);
    Task<ServiceCompanyDto> UpdateServiceCompanyAsync(Guid id, SaveServiceCompanyDto input);
    Task DeleteServiceCompanyAsync(Guid id);
}
