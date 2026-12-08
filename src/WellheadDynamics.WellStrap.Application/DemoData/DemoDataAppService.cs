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
    private readonly DemoDetailLoader _detailLoader;
    private readonly IAbpDistributedLock _lock;

    public DemoDataAppService(
        IRepository<Well, Guid> wells, DemoDataLoader loader, DemoDetailLoader detailLoader, IAbpDistributedLock distributedLock)
    {
        _detailLoader = detailLoader;
        _wells = wells;
        _loader = loader;
        _lock = distributedLock;
    }

    public async Task<DemoDataStatusDto> GetStatusAsync()
    {
        var count = await _wells.GetCountAsync();
        var demoWells = count == 0 ? new System.Collections.Generic.List<Guid>() : await _detailLoader.GetDemoWellIdsAsync();
        return new DemoDataStatusDto
        {
            CanLoad = count == 0,
            WellCount = count,
            CanAddDetail = demoWells.Count > 0 && !await _detailLoader.AnyDetailAsync(demoWells)
        };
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
        await CurrentUnitOfWork!.SaveChangesAsync();
        await AddDetailToDemoWellsAsync(today);
    }

    public async Task AddDetailAsync()
    {
        await using var handle = await _lock.TryAcquireAsync($"DemoData:{CurrentTenant.Id}");
        if (handle == null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.AlreadyRunning);
        }

        var demoWells = await _detailLoader.GetDemoWellIdsAsync();
        if (demoWells.Count == 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.NoDemoWells);
        }

        if (await _detailLoader.AnyDetailAsync(demoWells))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.DetailAlreadyLoaded);
        }

        await AddDetailToDemoWellsAsync(DateOnly.FromDateTime(Clock.Now));
    }

    /// <summary>
    /// Plans the detail from the demo wells as the tenant has them now, not from a rebuilt wells plan:
    /// the wells plan depends on the day it was built, and the detail has to fit the wells that exist.
    /// </summary>
    private async Task AddDetailToDemoWellsAsync(DateOnly today)
    {
        var wells = await _detailLoader.ReadWellsAsync();
        await _detailLoader.LoadAsync(DemoDetailPlanBuilder.Build(wells, today));
    }
}
