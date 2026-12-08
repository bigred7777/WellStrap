using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

[Authorize(WellStrapPermissions.DemoData)]
public class DemoDataAppService : WellStrapAppService, IDemoDataAppService
{
    private readonly IRepository<Well, Guid> _wells;
    private readonly DemoDataLoader _loader;
    private readonly IAbpDistributedLock _lock;

    public DemoDataAppService(IRepository<Well, Guid> wells, DemoDataLoader loader, IAbpDistributedLock distributedLock)
    {
        _wells = wells;
        _loader = loader;
        _lock = distributedLock;
    }

    public async Task<DemoDataStatusDto> GetStatusAsync()
    {
        var count = await _wells.GetCountAsync();
        return new DemoDataStatusDto { CanLoad = count == 0, WellCount = count };
    }

    public async Task LoadAsync()
    {
        // One load per tenant at a time; a second request is turned away rather than queued.
        await using var handle = await _lock.TryAcquireAsync($"DemoData:{CurrentTenant.Id}");
        if (handle == null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.AlreadyRunning);
        }

        if (await _wells.AnyAsync())
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.TenantNotEmpty);
        }

        var today = DateOnly.FromDateTime(Clock.Now);
        await _loader.LoadAsync(DemoDataPlanBuilder.Build(today));
    }
}
