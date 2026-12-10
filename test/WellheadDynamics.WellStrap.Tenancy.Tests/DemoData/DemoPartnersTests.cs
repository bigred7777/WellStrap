using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.Partners;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Tenancy.Production;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

public class DemoPartnersTests : ProductionTestBase
{
    private IDemoDataAppService Demo => GetRequiredService<IDemoDataAppService>();
    private IPartnersAppService Partners => GetRequiredService<IPartnersAppService>();

    private async Task CheckLoadedAsync(bool withTargets)
    {
        (await Demo.GetStatusAsync()).CanAddPartners.ShouldBeFalse();
        (await Should.ThrowAsync<BusinessException>(() => Demo.AddPartnersAsync())).Code.ShouldBe("WellStrap:DemoData:PartnersAlreadyLoaded");

        var partners = (await Partners.GetListAsync(true)).Items;
        partners.Count.ShouldBe(12);
        var wells = await GetRequiredService<IRepository<Well, Guid>>().GetListAsync();
        var links = await GetRequiredService<IRepository<WellPartner, Guid>>().GetListAsync();
        links.Select(x => x.WellId).Distinct().Count().ShouldBe(wells.Count);
        partners.Single(x => string.Equals(x.Name, DemoDataPlanBuilder.OperatorName, StringComparison.OrdinalIgnoreCase)).WellCount.ShouldBe(wells.Count);
        var totals = links.GroupBy(x => x.WellId).Select(x => x.Sum(l => l.WorkingInterest ?? 0)).ToList();
        totals.Count(x => x > 1).ShouldBe(2);

        // What the well's card shows for one of the two.
        var over = links.GroupBy(x => x.WellId).First(x => x.Sum(l => l.WorkingInterest ?? 0) > 1).Key;
        (await Partners.GetForWellAsync(over)).IsOver.ShouldBeTrue();

        var targets = await GetRequiredService<IRepository<ProductionTarget, Guid>>().GetListAsync();
        if (!withTargets)
        {
            // Wells with no tests yet have nothing to base a target on.
            targets.ShouldBeEmpty();
            return;
        }

        targets.Select(x => x.CompletionId).Distinct().Count().ShouldBeGreaterThan(20);
        foreach (var completion in targets.GroupBy(x => x.CompletionId))
        {
            var periods = completion.OrderBy(x => x.From).ToList();
            periods.Last().To.ShouldBeNull();
            for (var i = 1; i < periods.Count; i++)
            {
                periods[i].From.ShouldBeGreaterThan(periods[i - 1].To!.Value);
            }
        }
    }

    [Fact]
    public async Task A_demo_load_has_partners_in_every_well_and_targets_on_some()
    {
        var tenant = await NewTenantAsync("demo-partners");
        await InTenantAsync(tenant, () => Demo.LoadAsync());
        await InTenantAsync(tenant, () => CheckLoadedAsync(withTargets: true));
    }

    [Fact]
    public async Task Add_partners_completes_a_tenant_loaded_before_this_stage_once()
    {
        var tenant = await NewTenantAsync("demo-partners-add");

        // Wells only, the way an early stage loaded them. A partner of the operator's name is already there.
        await InTenantAsync(tenant, () => GetRequiredService<DemoDataLoader>().LoadAsync(DemoDataPlanBuilder.Build(Today)));
        await InTenantAsync(tenant, async () =>
        {
            await Partners.CreateAsync(new SavePartnerDto { Name = DemoDataPlanBuilder.OperatorName.ToUpperInvariant(), Contact = "Kept" });
            (await Demo.GetStatusAsync()).CanAddPartners.ShouldBeTrue();
            await Demo.AddPartnersAsync();
        });
        await InTenantAsync(tenant, async () =>
        {
            await CheckLoadedAsync(withTargets: false);
            (await Partners.GetListAsync()).Items.Single(x => x.Contact == "Kept").WellCount.ShouldBeGreaterThan(0);
        });
    }

    [Fact]
    public async Task A_tenant_with_no_demo_wells_is_not_offered_partners()
    {
        var tenant = await NewTenantAsync("demo-partners-none");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            (await Demo.GetStatusAsync()).CanAddPartners.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddPartnersAsync())).Code.ShouldBe("WellStrap:DemoData:NoDemoWells");
            (await Partners.GetListAsync(true)).Items.ShouldBeEmpty();
        });
    }
}
