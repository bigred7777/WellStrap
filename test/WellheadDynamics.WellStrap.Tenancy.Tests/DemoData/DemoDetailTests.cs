using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

public class DemoDetailTests : WellsTestBase
{
    private IDemoDataAppService Demo => GetRequiredService<IDemoDataAppService>();
    private IWellsAppService Wells => GetRequiredService<IWellsAppService>();
    private IWellDetailAppService Detail => GetRequiredService<IWellDetailAppService>();

    private async Task<Dictionary<string, WellDetailDto>> CaseWellsAsync()
    {
        var page = await Wells.GetListAsync(new WellListInput { Filter = "Mesa Verde", MaxResultCount = 100 });
        var result = new Dictionary<string, WellDetailDto>();
        foreach (var row in page.Items.Where(x => x.LeaseName == "Mesa Verde Unit"))
        {
            result[row.WellNumber] = await Detail.GetAsync(row.Id);
        }

        return result;
    }

    // Loading 300 wells with their detail takes most of a minute, so the checks that only read a loaded
    // tenant share one load.
    [Fact]
    public async Task Load_fills_wells_and_detail_and_the_named_cases_read_back()
    {
        var tenant = await NewTenantAsync("detail-load");
        await InTenantAsync(tenant, () => Demo.LoadAsync());
        await InTenantAsync(tenant, async () =>
        {
            var status = await Demo.GetStatusAsync();
            status.WellCount.ShouldBe(300);
            status.CanAddDetail.ShouldBeFalse();

            var wells = await CaseWellsAsync();
            wells.Count.ShouldBe(20);
            NamedCasesReadBack(wells);
            Wells_13_and_15_to_18_each_show_exactly_their_warning(wells);
            await No_ordinary_demo_well_shows_a_warning();

            (await Should.ThrowAsync<BusinessException>(() => Demo.AddDetailAsync())).Code.ShouldBe("WellStrap:DemoData:DetailAlreadyLoaded");
        });
    }

    private static void NamedCasesReadBack(Dictionary<string, WellDetailDto> wells)
    {
        var liner = wells["9"].Wellbores[0].Strings.Single(x => x.Kind == StringKind.Liner);
        liner.TopDepth.ShouldBeGreaterThan(1000);
        liner.BottomDepth.ShouldBe(wells["9"].Wellbores[0].TotalDepth - 10);
        liner.Components[0].Top.ShouldBe(liner.TopDepth);

        var plugged = wells["10"].Wellbores[0];
        plugged.Plugs.Count.ShouldBe(3);
        plugged.Plugs.All(x => x.IsInHole).ShouldBeTrue();
        plugged.Completions[0].Strings.All(x => !x.IsInHole).ShouldBeTrue();

        var tubing = wells["11"].Wellbores[0].Completions[0].Strings.Where(x => x.Kind == StringKind.Tubing).ToList();
        tubing.Count.ShouldBe(4);
        tubing.Count(x => x.IsInHole).ShouldBe(1);

        var perforations = wells["12"].Wellbores[0].Completions[0].Perforations;
        perforations.Count(x => x.IsOpen).ShouldBe(1);
        perforations.Count(x => !x.IsOpen).ShouldBe(1);

        wells["2H"].Wellbores.Count.ShouldBe(2);
        // The sidetrack names the original hole and where it leaves it.
        wells["2H"].Wellbores[1].ParentWellboreId.ShouldBe(wells["2H"].Wellbores[0].Id);
        wells["2H"].Wellbores[1].KickOffPoint.ShouldNotBeNull();
        wells["2H"].Wellbores[0].ParentWellboreId.ShouldBeNull();
        wells["2H"].Wellbores[1].Strings.Single().TopDepth.ShouldBe(wells["2H"].Wellbores[1].KickOffPoint!.Value - 200);
        wells["2H"].Wellbores[0].Strings.Count.ShouldBe(2);
        wells["2H"].Wellbores[1].Strings.Single().Kind.ShouldBe(StringKind.Liner);
        wells["2H"].Wellbores[1].Completions[0].Strings.Single().IsInHole.ShouldBeTrue();
        wells["2H"].Wellbores[0].CementJobs.Count.ShouldBe(2);
        wells["2H"].Wellbores[0].FormationTops.Count.ShouldBe(4);
    }

    private static void Wells_13_and_15_to_18_each_show_exactly_their_warning(Dictionary<string, WellDetailDto> wells)
    {
        var kinds = wells.ToDictionary(x => x.Key, x => x.Value.Warnings.Select(w => (WellCheckKind)w.Kind).Distinct().OrderBy(k => k).ToList());

        kinds["13"].ShouldBe(new[] { WellCheckKind.MainPipeWithoutDiameter });
        kinds["15"].ShouldBe(new[] { WellCheckKind.DeeperThanTotalDepth });
        kinds["16"].ShouldBe(new[] { WellCheckKind.LargerThanHole });
        kinds["17"].ShouldBe(new[] { WellCheckKind.LargerThanOuterCasing });
        kinds["18"].ShouldBe(new[] { WellCheckKind.PerforationOutsideCasing });
        wells["15"].Warnings.Count.ShouldBe(1);
        wells["18"].Warnings.Count.ShouldBe(1);

        var clean = kinds.Where(x => x.Key is not ("13" or "15" or "16" or "17" or "18")).ToList();
        clean.Where(x => x.Value.Count > 0).Select(x => $"{x.Key}: {string.Join(",", x.Value)}").ShouldBeEmpty();
    }

    private async Task No_ordinary_demo_well_shows_a_warning()
    {
        var rows = new List<WellListItemDto>();
        for (var skip = 0; skip < 300; skip += 100)
        {
            rows.AddRange((await Wells.GetListAsync(new WellListInput { SkipCount = skip, MaxResultCount = 100 })).Items);
        }

        var noisy = new List<string>();
        foreach (var row in rows.Where(x => x.LeaseName != "Mesa Verde Unit"))
        {
            var detail = await Detail.GetAsync(row.Id);
            if (detail.Warnings.Count > 0)
            {
                noisy.Add($"{row.LeaseName} {row.WellNumber}: {detail.Warnings[0].Message}");
            }
        }

        rows.Select(x => x.Id).Distinct().Count().ShouldBe(300);
        noisy.ShouldBeEmpty();
    }

    [Fact]
    public async Task Add_detail_completes_a_tenant_loaded_before_this_stage_and_leaves_its_own_wells_alone()
    {
        var tenant = await NewTenantAsync("detail-add");
        var loadedOn = new DateOnly(2026, 6, 1);
        var plan = DemoDataPlanBuilder.Build(loadedOn);
        Guid own = default;

        // Wells only, the way the previous stage loaded them, and on an earlier day.
        await InTenantAsync(tenant, () => GetRequiredService<DemoDataLoader>().LoadAsync(plan));
        await InTenantAsync(tenant, async () =>
        {
            // What is planned from the database is what would have been planned from the wells plan.
            var read = await GetRequiredService<DemoDetailLoader>().ReadWellsAsync();
            read.Leases.Sum(x => x.Wells.Count).ShouldBe(300);
            Sorted(DemoDetailPlanBuilder.Build(read, loadedOn)).ShouldBe(Sorted(DemoDetailPlanBuilder.Build(plan, loadedOn)));

            var cases = await CaseWellsAsync();
            cases["9"].Wellbores[0].Strings.ShouldBeEmpty();
            var leaseId = (await Wells.GetAsync(cases["9"].WellId)).LeaseId;
            var created = await GetRequiredService<WellManager>().CreateAsync(leaseId, "99", null);
            await GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<Well, Guid>>().InsertAsync(created, autoSave: true);
            own = created.Id;

            (await Demo.GetStatusAsync()).CanAddDetail.ShouldBeTrue();
            await Demo.AddDetailAsync();
        });
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddDetail.ShouldBeFalse();
            var wells = await CaseWellsAsync();
            wells["9"].Wellbores[0].Strings.Count.ShouldBe(3);
            wells["2H"].Wellbores[1].Strings.Count.ShouldBe(1);
            wells.Values.SelectMany(x => x.Warnings).Select(x => (WellCheckKind)x.Kind).Distinct().Count().ShouldBe(5);
            wells["99"].Wellbores[0].Strings.ShouldBeEmpty();
            wells["99"].Wellbores[0].HoleSections.ShouldBeEmpty();
            wells["99"].WellId.ShouldBe(own);
        });
    }

    // The database gives 9100.0 where the plan has 9100; the numbers are the same.
    private static string Sorted(DemoDetailPlan detail) => System.Text.RegularExpressions.Regex.Replace(
        JsonSerializer.Serialize(detail.Wells.OrderBy(x => x.LeaseName, StringComparer.Ordinal).ThenBy(x => x.WellNumber, StringComparer.Ordinal)),
        @"(\d)\.0+(?=[,}\]])", "$1");

    [Fact]
    public async Task Add_detail_without_demo_wells_is_refused()
    {
        var tenant = await NewTenantAsync("detail-none");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            (await Demo.GetStatusAsync()).CanAddDetail.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddDetailAsync())).Code.ShouldBe("WellStrap:DemoData:NoDemoWells");
        });
    }
}
