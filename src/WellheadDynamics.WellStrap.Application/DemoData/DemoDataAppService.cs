using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Production;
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
    private readonly DemoGaugingLoader _gaugingLoader;
    private readonly DemoTestLoader _testLoader;
    private IRepository<BatteryDailyProduction, Guid> _production => LazyServiceProvider.LazyGetRequiredService<IRepository<BatteryDailyProduction, Guid>>();
    private IRepository<BatteryAllocationDay, Guid> _allocationDays => LazyServiceProvider.LazyGetRequiredService<IRepository<BatteryAllocationDay, Guid>>();
    private AllocationCalculator Allocations => LazyServiceProvider.LazyGetRequiredService<AllocationCalculator>();
    private readonly IAbpDistributedLock _lock;

    public DemoDataAppService(
        IRepository<Well, Guid> wells, DemoDataLoader loader, DemoDetailLoader detailLoader, DemoGaugingLoader gaugingLoader,
        DemoTestLoader testLoader, IAbpDistributedLock distributedLock)
    {
        _testLoader = testLoader;
        _gaugingLoader = gaugingLoader;
        _detailLoader = detailLoader;
        _wells = wells;
        _loader = loader;
        _lock = distributedLock;
    }

    public async Task<DemoDataStatusDto> GetStatusAsync()
    {
        var count = await _wells.GetCountAsync();
        var demoWells = count == 0 ? new System.Collections.Generic.List<Guid>() : await _detailLoader.GetDemoWellIdsAsync();
        var demoBatteries = await _gaugingLoader.GetDemoBatteriesAsync();
        return new DemoDataStatusDto
        {
            CanLoad = count == 0,
            WellCount = count,
            CanAddDetail = demoWells.Count > 0 && !await _detailLoader.AnyDetailAsync(demoWells),

            // Only beside demo wells: a battery that merely shares a demo battery's name is not demo data.
            CanAddGauging = demoWells.Count > 0 && demoBatteries.Count > 0 && !await _gaugingLoader.AnyGaugingAsync(demoBatteries),
            CanAddTests = demoWells.Count > 0 && !await _testLoader.AnyEntriesAsync(demoWells),
            CanAddAllocations = await _production.AnyAsync() && !await _allocationDays.AnyAsync(),
            CanAddSurveys = demoWells.Count > 0 && !await SurveyLoader.AnySurveysAsync(demoWells),
            CanAddEvents = demoWells.Count > 0 && !await EventLoader.AnyEventsAsync(demoWells),
            CanAddCosts = demoWells.Count > 0 && !await CostLoader.AnyCostsAsync(demoWells) && (await CostLoader.ReadJobsAsync(demoWells)).Count > 0,
            CanAddPartners = demoWells.Count > 0 && !await PartnerLoader.AnyAsync(demoWells),
            CanAddDrilling = demoWells.Count > 0 && !await DrillingLoader.AnyAsync(demoWells),
            CanAddRegulatory = demoWells.Count > 0 && await RegulatoryLoader.AnyToSetAsync(demoWells),
            CanAddPumpingUnits = demoWells.Count > 0 && !await PumpingUnitLoader.AnyAsync(demoWells)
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
        await AddSurveysToDemoWellsAsync();

        // Tests and events before gauging: each battery day is then shared among its wells as it is worked
        // out, with the wells that were down taking less.
        await AddTestsToDemoWellsAsync(today);
        await AddEventsToDemoWellsAsync();
        await AddGaugingToDemoBatteriesAsync(today);
        await AddCostsToDemoJobsAsync(await _detailLoader.GetDemoWellIdsAsync());
        await AddPartnersToDemoWellsAsync(await _detailLoader.GetDemoWellIdsAsync());
        await AddDrillingToDemoWellsAsync(await _detailLoader.GetDemoWellIdsAsync());
        await CurrentUnitOfWork!.SaveChangesAsync();
        await RegulatoryLoader.SetUpAsync(await _detailLoader.GetDemoWellIdsAsync());
        await CurrentUnitOfWork!.SaveChangesAsync();
        await PumpingUnitLoader.LoadAsync(await _detailLoader.GetDemoWellIdsAsync());
    }

    public async Task AddAllocationsAsync()
    {
        await using var handle = await _lock.TryAcquireAsync($"DemoData:{CurrentTenant.Id}");
        if (handle == null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.AlreadyRunning);
        }

        if (!await _production.AnyAsync())
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.NothingToAllocate);
        }

        if (await _allocationDays.AnyAsync())
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.AllocationsAlreadyLoaded);
        }

        // Closed days too: they were closed before allocation existed, and have never been shared out.
        await Allocations.AllChangedAsync(includeClosed: true);
    }

    public async Task AddTestsAsync()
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

        if (await _testLoader.AnyEntriesAsync(demoWells))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.TestsAlreadyLoaded);
        }

        await AddTestsToDemoWellsAsync(DateOnly.FromDateTime(Clock.Now));

        // The loader writes tests in bulk without having each one's days allocated again; once is enough.
        // Closed days too: the demo closed them before there was a test to share them by.
        await Allocations.AllChangedAsync(includeClosed: true);
    }

    /// <summary>Plans tests and injection from the demo completions as the tenant has them now.</summary>
    private async Task AddTestsToDemoWellsAsync(DateOnly today)
    {
        await CurrentUnitOfWork!.SaveChangesAsync();
        var completions = await _testLoader.ReadCompletionsAsync();
        await _testLoader.LoadAsync(DemoTestPlanBuilder.Build(completions.Select(x => x.Info).ToList(), today), completions);
    }

    public async Task AddGaugingAsync()
    {
        await using var handle = await _lock.TryAcquireAsync($"DemoData:{CurrentTenant.Id}");
        if (handle == null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.AlreadyRunning);
        }

        var demoBatteries = await _gaugingLoader.GetDemoBatteriesAsync();
        if (demoBatteries.Count == 0 || (await _detailLoader.GetDemoWellIdsAsync()).Count == 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.NoDemoBatteries);
        }

        if (await _gaugingLoader.AnyGaugingAsync(demoBatteries))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.GaugingAlreadyLoaded);
        }

        await AddGaugingToDemoBatteriesAsync(DateOnly.FromDateTime(Clock.Now));
    }

    /// <summary>Plans the gauging from the batteries and wells as the tenant has them now, as the detail is.</summary>
    private async Task AddGaugingToDemoBatteriesAsync(DateOnly today)
    {
        await CurrentUnitOfWork!.SaveChangesAsync();
        var batteries = await _gaugingLoader.ReadBatteriesAsync();
        await _gaugingLoader.LoadAsync(DemoGaugingPlanBuilder.Build(batteries, today));
    }

    private DemoSurveyLoader SurveyLoader => LazyServiceProvider.GetRequiredService<DemoSurveyLoader>();

    private DemoEventLoader EventLoader => LazyServiceProvider.GetRequiredService<DemoEventLoader>();

    public async Task AddEventsAsync()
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

        if (await EventLoader.AnyEventsAsync(demoWells))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.EventsAlreadyLoaded);
        }

        await AddEventsToDemoWellsAsync();
    }

    private DemoPartnerLoader PartnerLoader => LazyServiceProvider.GetRequiredService<DemoPartnerLoader>();

    public async Task AddPartnersAsync()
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

        if (await PartnerLoader.AnyAsync(demoWells))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.PartnersAlreadyLoaded);
        }

        await AddPartnersToDemoWellsAsync(demoWells);
    }

    /// <summary>Plans partners and targets from the demo wells as the tenant has them now, tests and all.</summary>
    private async Task AddPartnersToDemoWellsAsync(System.Collections.Generic.List<Guid> demoWells)
    {
        await CurrentUnitOfWork!.SaveChangesAsync();
        await PartnerLoader.LoadAsync(DemoPartnerPlanBuilder.Build(await PartnerLoader.ReadWellsAsync(demoWells), DateOnly.FromDateTime(Clock.Now)));
    }

    private DemoDrillingLoader DrillingLoader => LazyServiceProvider.GetRequiredService<DemoDrillingLoader>();

    public async Task AddDrillingAsync()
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

        if (await DrillingLoader.AnyAsync(demoWells))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.DrillingAlreadyLoaded);
        }

        await AddDrillingToDemoWellsAsync(demoWells);
    }

    /// <summary>Plans a drilling job for two of the demo wells as the tenant has them now.</summary>
    private async Task AddDrillingToDemoWellsAsync(System.Collections.Generic.List<Guid> demoWells)
    {
        await CurrentUnitOfWork!.SaveChangesAsync();
        await DrillingLoader.LoadAsync(DemoDrillingPlanBuilder.Build(await DrillingLoader.ReadWellsAsync(demoWells)));
    }

    private DemoPumpingUnitLoader PumpingUnitLoader => LazyServiceProvider.GetRequiredService<DemoPumpingUnitLoader>();

    public async Task AddPumpingUnitsAsync()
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

        if (await PumpingUnitLoader.AnyAsync(demoWells))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.PumpingUnitsAlreadyLoaded);
        }

        await PumpingUnitLoader.LoadAsync(demoWells);
    }

    private DemoRegulatoryLoader RegulatoryLoader => LazyServiceProvider.GetRequiredService<DemoRegulatoryLoader>();

    public async Task AddRegulatoryAsync()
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

        await RegulatoryLoader.SetUpAsync(demoWells);
    }

    private DemoCostLoader CostLoader => LazyServiceProvider.GetRequiredService<DemoCostLoader>();

    public async Task AddCostsAsync()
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

        if (await CostLoader.AnyCostsAsync(demoWells))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.CostsAlreadyLoaded);
        }

        if (await AddCostsToDemoJobsAsync(demoWells) == 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.NoDemoJobs);
        }
    }

    /// <summary>Plans the costs from the demo wells' rig jobs as the tenant has them now. Answers how many jobs there were.</summary>
    private async Task<int> AddCostsToDemoJobsAsync(System.Collections.Generic.List<Guid> demoWells)
    {
        await CurrentUnitOfWork!.SaveChangesAsync();
        var jobs = await CostLoader.ReadJobsAsync(demoWells);
        if (jobs.Count > 0)
        {
            // With no jobs nothing is written, not even the service companies.
            await CostLoader.LoadAsync(DemoCostPlanBuilder.Build(jobs));
        }

        return jobs.Count;
    }

    /// <summary>Plans the events from the demo wells as the tenant has them now, and from the time it is now.</summary>
    private async Task AddEventsToDemoWellsAsync()
    {
        await CurrentUnitOfWork!.SaveChangesAsync();
        var wells = await _detailLoader.ReadWellsAsync();
        await EventLoader.LoadAsync(DemoEventPlanBuilder.Build(wells, Clock.Now), await _detailLoader.GetDemoWellIdsAsync());
    }

    public async Task AddSurveysAsync()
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

        if (await SurveyLoader.AnySurveysAsync(demoWells))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.DemoData.SurveysAlreadyLoaded);
        }

        await AddSurveysToDemoWellsAsync();
    }

    /// <summary>Plans the surveys from the demo wells as the tenant has them now, so they fit the depths that exist.</summary>
    private async Task AddSurveysToDemoWellsAsync()
    {
        var wells = await _detailLoader.ReadWellsAsync();
        await SurveyLoader.LoadAsync(DemoSurveyPlanBuilder.Build(wells), await _detailLoader.GetDemoWellIdsAsync());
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
