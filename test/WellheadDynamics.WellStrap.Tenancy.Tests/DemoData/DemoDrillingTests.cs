using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.Drilling;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Tenancy.Production;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

public class DemoDrillingTests : ProductionTestBase
{
    private IDemoDataAppService Demo => GetRequiredService<IDemoDataAppService>();
    private IDrillingAppService Drilling => GetRequiredService<IDrillingAppService>();
    private IJobCostsAppService Costs => GetRequiredService<IJobCostsAppService>();

    private async Task CheckLoadedAsync(bool withCosts)
    {
        (await Demo.GetStatusAsync()).CanAddDrilling.ShouldBeFalse();
        (await Should.ThrowAsync<BusinessException>(() => Demo.AddDrillingAsync())).Code.ShouldBe("WellStrap:DemoData:DrillingAlreadyLoaded");

        var jobs = await GetRequiredService<IRepository<DrillingJob, Guid>>().GetListAsync();
        jobs.Count.ShouldBe(2);
        jobs.Select(x => x.WellId).ShouldBeUnique();
        foreach (var job in jobs)
        {
            var page = await Drilling.GetAsync(job.WellEventId);
            page.Days.Count.ShouldBeInRange(9, 12);
            page.Days.ShouldAllBe(x => x.Hours == 24m && x.Depth != null && x.MudWeight != null);
            page.Days.Last().Depth.ShouldBe(job.ProposedDepth);
            page.Days.Sum(x => x.Made).ShouldBe(job.ProposedDepth);
            page.Bits.Count.ShouldBeInRange(2, 3);
            page.Bits.ShouldAllBe(x => x.Mismatch == null && x.RunCount > 0 && x.FeetPerHour > 0);

            var well = await GetRequiredService<IRepository<Well, Guid>>().GetAsync(job.WellId);
            var bore = well.Wellbores.Single(x => x.Id == job.WellboreId);
            (bore.SpudDate, bore.ProposedDepth).ShouldBe((page.Days[0].Date, job.ProposedDepth));
            bore.TotalDepthDate.ShouldBe(page.Days.First(x => x.Depth == job.ProposedDepth).Date);
            page.Days.Select(x => x.DaysFromSpud).ShouldBe(Enumerable.Range(0, page.Days.Count));

            // The job was over before the well made anything.
            var completions = (await GetRequiredService<IRepository<Completion, Guid>>().GetListAsync(x => x.WellId == job.WellId)).Select(x => x.Id).ToList();
            var allocated = await GetRequiredService<IRepository<WellDailyAllocation, Guid>>().GetListAsync(x => completions.Contains(x.CompletionId));
            if (allocated.Count > 0)
            {
                page.Days.Last().Date.ShouldBeLessThan(allocated.Min(x => x.Date));
            }

            var day = await Drilling.GetDayAsync(job.WellEventId, page.Days[1].DayId);
            (day.LogHours, day.Lines.Count >= 2, day.Runs.Count).ShouldBe((24m, true, 1));

            var costs = await Costs.GetAsync(job.WellEventId);
            if (withCosts)
            {
                costs.AfeNumber.ShouldStartWith("D-");
                costs.Remaining!.Value.ShouldBeGreaterThan(0);
                page.Days.ShouldAllBe(x => x.Cost > 0);
                page.CostsByClass!.Select(x => x.Class).ShouldBe(new DrillingClass?[] { DrillingClass.IntangibleDrilling, DrillingClass.TangibleDrilling });
            }
            else
            {
                (costs.AfeNumber, costs.Spent).ShouldBe((null, 0m));
            }
        }
    }

    [Fact]
    public async Task A_demo_load_has_two_drilling_jobs_with_logs_bits_and_costs()
    {
        var tenant = await NewTenantAsync("demo-drilling");
        await InTenantAsync(tenant, () => Demo.LoadAsync());
        await InTenantAsync(tenant, () => CheckLoadedAsync(withCosts: true));
    }

    [Fact]
    public async Task Add_drilling_completes_a_tenant_loaded_before_this_stage_once_and_without_expense_items_adds_no_costs()
    {
        var tenant = await NewTenantAsync("demo-drilling-add");
        await InTenantAsync(tenant, () => GetRequiredService<DemoDataLoader>().LoadAsync(DemoDataPlanBuilder.Build(Today)));
        await InTenantAsync(tenant, async () =>
        {
            // A tenant that keeps no expense items gets the jobs without costs.
            var items = GetRequiredService<IRepository<ExpenseItem, Guid>>();
            await items.DeleteManyAsync(await items.GetListAsync(), autoSave: true);
            (await Demo.GetStatusAsync()).CanAddDrilling.ShouldBeTrue();
            await Demo.AddDrillingAsync();
        });
        await InTenantAsync(tenant, async () =>
        {
            await CheckLoadedAsync(withCosts: false);
            (await GetRequiredService<IRepository<ExpenseItem, Guid>>().GetListAsync()).ShouldBeEmpty();
            (await GetRequiredService<IRepository<ServiceCompany, Guid>>().GetListAsync()).ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task With_no_demo_wells_nothing_is_written()
    {
        var tenant = await NewTenantAsync("demo-drilling-none");
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddDrilling.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddDrillingAsync())).Code.ShouldBe("WellStrap:DemoData:NoDemoWells");
            (await GetRequiredService<IRepository<WellEvent, Guid>>().GetListAsync()).ShouldBeEmpty();
        });
    }
}
