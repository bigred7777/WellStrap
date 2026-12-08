using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells;

public class HoleAndCementTests : WellDetailTestBase
{
    private DownholeManager Downhole => GetRequiredService<DownholeManager>();
    private IRepository<HoleSection, Guid> Holes => GetRequiredService<IRepository<HoleSection, Guid>>();
    private IRepository<CementJob, Guid> Jobs => GetRequiredService<IRepository<CementJob, Guid>>();
    private IListsAppService Lists => GetRequiredService<IListsAppService>();

    private async Task ShouldRefuseAsync(Func<Task> action, string code)
    {
        (await Should.ThrowAsync<BusinessException>(action)).Code.ShouldBe(code);
    }

    private async Task<HoleSection> AddHoleAsync(Detail d, decimal top, decimal bottom, decimal diameter, Guid? wellboreId = null)
    {
        var section = await Downhole.AddHoleSectionAsync(d.Well, wellboreId ?? d.WellboreId, top, bottom, diameter);
        return await Holes.InsertAsync(section, autoSave: true);
    }

    [Fact]
    public async Task Hole_section_bottom_must_be_below_its_top()
    {
        var tenant = await NewTenantAsync("hc-bottom");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await ShouldRefuseAsync(() => AddHoleAsync(d, 450, 450, 12.25m), "WellStrap:Hole:BottomNotBelowTop");
            await ShouldRefuseAsync(() => AddHoleAsync(d, 450, 100, 12.25m), "WellStrap:Hole:BottomNotBelowTop");
        });
    }

    [Fact]
    public async Task Overlapping_hole_sections_are_refused_but_adjoining_ones_are_fine()
    {
        var tenant = await NewTenantAsync("hc-overlap");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await AddHoleAsync(d, 0, 450, 17.5m);
            var second = await AddHoleAsync(d, 450, 4200, 12.25m);
            await ShouldRefuseAsync(() => AddHoleAsync(d, 400, 900, 8.75m), "WellStrap:Hole:Overlap");
            await ShouldRefuseAsync(() => Downhole.ChangeHoleSectionAsync(second, 449, 4200, 12.25m), "WellStrap:Hole:Overlap");
            await Downhole.ChangeHoleSectionAsync(second, 450, 4300, 12.25m);
        });
    }

    [Fact]
    public async Task Hole_sections_of_two_wellbores_do_not_conflict()
    {
        var tenant = await NewTenantAsync("hc-twobores");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var sidetrack = d.Well.AddWellbore(Guid.NewGuid());
            await GetRequiredService<IRepository<Wellbore, Guid>>().InsertAsync(sidetrack, autoSave: true);
            await AddHoleAsync(d, 0, 4200, 12.25m);
            await AddHoleAsync(d, 0, 4200, 8.75m, sidetrack.Id);
            await ShouldRefuseAsync(() => AddHoleAsync(d, 0, 100, 8.75m, Guid.NewGuid()), "WellStrap:Detail:NotInThisWell");
        });
    }

    [Fact]
    public async Task Cement_job_may_name_a_casing_string_of_the_same_wellbore_only()
    {
        var tenant = await NewTenantAsync("hc-string");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var casing = await RunAsync(d, d.Surface, "2012-03-01");
            var tubing = await RunAsync(d, d.Tubing, "2012-04-01", onCompletion: true);
            var sidetrack = d.Well.AddWellbore(Guid.NewGuid());
            await GetRequiredService<IRepository<Wellbore, Guid>>().InsertAsync(sidetrack, autoSave: true);
            var otherCasing = await RunAsync(d, d.Surface, "2015-03-01", wellboreId: sidetrack.Id);

            var job = await Downhole.AddCementJobAsync(d.Well, d.WellboreId, casing.Id, 0, 450, d.Circulated, new DateOnly(2012, 3, 2));
            job.StringId.ShouldBe(casing.Id);

            await ShouldRefuseAsync(
                () => Downhole.AddCementJobAsync(d.Well, d.WellboreId, tubing.Id, 0, 450, null, null), "WellStrap:Cement:StringNotCasing");
            await ShouldRefuseAsync(
                () => Downhole.AddCementJobAsync(d.Well, d.WellboreId, otherCasing.Id, 0, 450, null, null), "WellStrap:Cement:StringNotCasing");
            await ShouldRefuseAsync(
                () => Downhole.AddCementJobAsync(d.Well, d.WellboreId, null, 450, 450, null, null), "WellStrap:Cement:BottomNotBelowTop");
            await ShouldRefuseAsync(
                () => Downhole.AddCementJobAsync(d.Well, d.WellboreId, null, 0, 450, Guid.NewGuid(), null), "WellStrap:Detail:UnknownReference");
        });
    }

    [Fact]
    public async Task Cement_stages_are_kept_in_order_and_replaced_as_a_set()
    {
        var tenant = await NewTenantAsync("hc-stages");
        Guid jobId = default;
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var job = await Downhole.AddCementJobAsync(d.Well, d.WellboreId, null, 0, 4200, null, null);
            job.ReplaceStages(new[]
            {
                new CementStageValues(CementStageKind.Lead, 650, "C", 12.8m, 1.9m),
                new CementStageValues(CementStageKind.Tail, 200, "C", 14.8m, 1.33m)
            }, Guid.NewGuid);
            await Jobs.InsertAsync(job, autoSave: true);
            jobId = job.Id;
        });
        await InTenantAsync(tenant, async () =>
        {
            var job = await Jobs.GetAsync(jobId);
            job.Stages.OrderBy(x => x.Sequence).Select(x => (x.Sequence, x.Kind, x.Sacks)).ShouldBe(new[]
            {
                (1, CementStageKind.Lead, (int?)650), (2, CementStageKind.Tail, (int?)200)
            });

            job.ReplaceStages(new[] { new CementStageValues(CementStageKind.Tail, 300) }, Guid.NewGuid);
            await Jobs.UpdateAsync(job, autoSave: true);
        });
        await InTenantAsync(tenant, async () =>
        {
            (await Jobs.GetAsync(jobId)).Stages.Single().Sacks.ShouldBe(300);
            (await GetRequiredService<IRepository<CementStage, Guid>>().GetCountAsync()).ShouldBe(1);
            var job = await Jobs.GetAsync(jobId);
            Should.Throw<BusinessException>(() => job.ReplaceStages(new[] { new CementStageValues(CementStageKind.Lead, -5) }, Guid.NewGuid))
                .Code.ShouldBe("WellStrap:Cement:InvalidStage");
        });
    }

    [Fact]
    public async Task Cement_top_method_in_use_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("hc-method");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var job = await Downhole.AddCementJobAsync(d.Well, d.WellboreId, null, 0, 450, d.Circulated, null);
            await Jobs.InsertAsync(job, autoSave: true);

            await ShouldRefuseAsync(() => Lists.DeleteCementTopMethodAsync(d.Circulated), "WellStrap:Lists:InUse");

            // Made inactive, it stays on the job that has it and is refused for a new one.
            await Lists.UpdateCementTopMethodAsync(d.Circulated, new SaveSimpleEntryDto { Name = "Circulated", IsActive = false });
            await Downhole.ChangeCementJobAsync(job, null, 0, 500, d.Circulated, null);
            await ShouldRefuseAsync(
                () => Downhole.AddCementJobAsync(d.Well, d.WellboreId, null, 500, 900, d.Circulated, null), "WellStrap:Detail:InactiveReference");
        });
    }

    [Fact]
    public async Task Depth_beyond_60000_and_diameter_above_60_are_refused()
    {
        var tenant = await NewTenantAsync("hc-limits");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await ShouldRefuseAsync(() => AddHoleAsync(d, 0, 60001, 12.25m), "WellStrap:Detail:InvalidDepth");
            await ShouldRefuseAsync(() => AddHoleAsync(d, -1, 100, 12.25m), "WellStrap:Detail:InvalidDepth");
            await ShouldRefuseAsync(() => AddHoleAsync(d, 0, 100, 60.5m), "WellStrap:Detail:InvalidDiameter");
            await ShouldRefuseAsync(() => AddHoleAsync(d, 0, 100, 0), "WellStrap:Detail:InvalidDiameter");
            await ShouldRefuseAsync(
                () => Downhole.AddCementJobAsync(d.Well, d.WellboreId, null, 0, 450, null, DateOnly.FromDateTime(DateTime.Now.AddDays(2))),
                "WellStrap:Detail:FutureDate");
        });
    }
}
