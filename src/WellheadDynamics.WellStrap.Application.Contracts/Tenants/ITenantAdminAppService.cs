using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Tenants;

/// <summary>Host administrators' management of tenants, their tier and their database.</summary>
public interface ITenantAdminAppService : IApplicationService
{
    Task<ListResultDto<TenantAdminDto>> GetListAsync();

    Task<TenantAdminDto> CreateAsync(CreateTenantDto input);

    Task<ConnectionTestResultDto> TestConnectionAsync(TestConnectionDto input);

    Task UpdateConnectionStringAsync(Guid id, UpdateConnectionStringDto input);

    Task ActivateAsync(Guid id);

    Task DeactivateAsync(Guid id);
}
