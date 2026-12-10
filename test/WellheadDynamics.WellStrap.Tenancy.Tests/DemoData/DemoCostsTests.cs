using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Tenancy.Production;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

public class DemoCostsTests : ProductionTestBase
{
    private IDemoDataAppService Demo => GetRequiredService<IDemoDataAppService>();
    private IRepository<WellEvent, Guid> EventRepository => GetRequiredService<IRepository<WellEvent, Guid>>();
    private IRepository<EventCost, Guid> CostRepository => GetRequiredService<IRepository<EventCost, Guid>>();

    private async Task CheckLoadedAsync()
    {
        (await Demo.GetStatusAsync()).CanAddCosts.ShouldBeFalse();
        (await Should.ThrowAsync<BusinessException>(() => Demo.AddCostsAsync())).Code.ShouldBe("WellStrap:DemoData:CostsAlreadyLoaded");

        // The rig jobs of the demo events. A demo drilling job keeps its own costs, which DemoDrillingTests checks.
        var drilling = (await EventRepository.GetListAsync(x => x.Category == WellEventCategory.Drilling)).Select(x => x.Id).ToHashSet();
        var events = (await EventRepository.GetListAsync(includeDetails: true)).Where(x => !drilling.Contains(x.Id)).ToList();
        var costs = (await CostRepository.GetListAsync()).Where(x => !drilling.Contains(x.WellEventId)).ToList();
        var jobs = events.Where(x => x.Days.Count >= 2).ToList();
        jobs.Count.ShouldBeGreaterThan(15);

        // Every rig job has costs on each of its days, and nothing else has any.
        costs.Select(x => x.WellEventId).Distinct().ShouldBe(jobs.Select(x => x.Id), ignoreOrder: true);
        foreach (var job in jobs)
        {
            job.ExpenseClass.ShouldNotBeNull();
            foreach (var day in job.Days)
            {
                costs.Count(x => x.WellEventDayId == day.Id).ShouldBeInRange(3, 6);
            }
        }

        var companies = await GetRequiredService<IJobCostListsAppService>().GetServiceCompaniesAsync(true);
        // Three for the rig jobs, and the contractor of each drilling job.
        companies.Items.Count.ShouldBe(3 + drilling.Count);
        costs.Count(x => x.ServiceCompanyId != null).ShouldBeGreaterThan(jobs.Count);

        var withAfe = jobs.Where(x => x.AfeNumber != null).ToList();
        withAfe.Count.ShouldBe(13);
        withAfe.Select(x => x.AfeNumber).Distinct().Count().ShouldBe(12);
        withAfe.Count(x => x.AfeAmount != null && costs.Where(c => c.WellEventId == x.Id).Sum(c => c.Amount) > x.AfeAmount).ShouldBe(2);

        // What the screen shows for a shared AFE.
        var shared = withAfe.GroupBy(x => x.AfeNumber).Single(x => x.Count() == 2).First();
        var shown = await GetRequiredService<IJobCostsAppService>().GetAsync(shared.Id);
        (shown.SharedAfe!.EventCount, shown.SharedAfe.Budget).ShouldBe((2, withAfe.Where(x => x.AfeNumber == shared.AfeNumber).Max(x => x.AfeAmount)));
        shown.Spent.ShouldBe(shown.Days.Sum(x => x.Total));
    }

    [Fact]
    public async Task A_demo_load_has_costs_on_every_rig_job()
    {
        var tenant = await NewTenantAsync("demo-costs");
        await InTenantAsync(tenant, () => Demo.LoadAsync());
        await InTenantAsync(tenant, CheckLoadedAsync);
    }

    [Fact]
    public async Task Add_costs_completes_a_tenant_loaded_before_this_stage_once()
    {
        var tenant = await NewTenantAsync("demo-costs-add");

        // Wells and events only, the way stage 9 loaded them. A company of the same name is already there.
        await InTenantAsync(tenant, () => GetRequiredService<DemoDataLoader>().LoadAsync(DemoDataPlanBuilder.Build(Today)));
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddCosts.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddCostsAsync())).Code.ShouldBe("WellStrap:DemoData:NoDemoJobs");
            await Demo.AddEventsAsync();
        });
        await InTenantAsync(tenant, async () =>
        {
            await GetRequiredService<IJobCostListsAppService>().CreateServiceCompanyAsync(new SaveServiceCompanyDto { Name = "llano well service" });
            (await CostRepository.GetCountAsync()).ShouldBe(0);
            (await Demo.GetStatusAsync()).CanAddCosts.ShouldBeTrue();
            await Demo.AddCostsAsync();
        });
        await InTenantAsync(tenant, CheckLoadedAsync);
    }

    [Fact]
    public async Task A_tenant_with_no_demo_wells_is_not_offered_costs()
    {
        var tenant = await NewTenantAsync("demo-costs-none");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            (await Demo.GetStatusAsync()).CanAddCosts.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddCostsAsync())).Code.ShouldBe("WellStrap:DemoData:NoDemoWells");
        });
    }
}
