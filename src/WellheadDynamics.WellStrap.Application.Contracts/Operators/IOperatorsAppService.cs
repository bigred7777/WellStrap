using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Operators;

public interface IOperatorsAppService : IApplicationService
{
    Task<ListResultDto<OperatorDto>> GetListAsync();
    Task<OperatorDto> GetAsync(Guid id);
    Task<OperatorDto> CreateAsync(SaveOperatorDto input);
    Task<OperatorDto> UpdateAsync(Guid id, SaveOperatorDto input);
    Task DeleteAsync(Guid id);
}

public interface ILeasesAppService : IApplicationService
{
    Task<ListResultDto<LeaseDto>> GetListAsync(Guid? operatorId = null);
    Task<LeaseDto> GetAsync(Guid id);
    Task<LeaseDto> CreateAsync(SaveLeaseDto input);
    Task<LeaseDto> UpdateAsync(Guid id, SaveLeaseDto input);
    Task DeleteAsync(Guid id);
}

public interface IBatteriesAppService : IApplicationService
{
    Task<ListResultDto<BatteryDto>> GetListAsync(bool includeInactive = false);
    Task<BatteryDto> GetAsync(Guid id);
    Task<BatteryDto> CreateAsync(SaveBatteryDto input);
    Task<BatteryDto> UpdateAsync(Guid id, SaveBatteryDto input);
    Task DeleteAsync(Guid id);
}
