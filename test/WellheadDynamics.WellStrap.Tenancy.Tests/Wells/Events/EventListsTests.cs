using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Data;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells.Events;

public class EventListsTests : WellEventTestBase
{
    private IListsAppService Lists => GetRequiredService<IListsAppService>();

    [Fact]
    public async Task A_tenant_starts_with_reasons_and_statuses_and_is_offered_them_only_once()
    {
        var tenant = await NewTenantAsync("we-lists");
        await InTenantAsync(tenant, async () =>
        {
            (await Lists.GetItemsAsync(ListKind.EventReason)).Items.Select(x => x.Name).ShouldBe(new[]
            {
                "Rod part", "Tubing leak", "Pump change", "Stuck pump", "Hole in casing", "Polished rod or stuffing box", "Pumping unit repair", "Electrical",
                "Flowline leak", "Weather", "Waiting on rig", "Other"
            });
            (await Lists.GetItemsAsync(ListKind.EventStatus)).Items.Select(x => x.Name).ShouldBe(new[] { "Waiting on orders", "Waiting on rig", "In progress", "Complete" });

            // The tenant drops one and renames another: they are its lists now.
            await Lists.DeleteItemAsync(await ReasonAsync("Weather"));
        });

        await GetRequiredService<IDataSeeder>().SeedAsync(new DataSeedContext(tenant));
        await InTenantAsync(tenant, async () =>
        {
            var reasons = (await Lists.GetItemsAsync(ListKind.EventReason, true)).Items.Select(x => x.Name).ToList();
            reasons.Count.ShouldBe(11);
            reasons.ShouldNotContain("Weather");
            (await Lists.GetItemsAsync(ListKind.EventStatus, true)).Items.Count.ShouldBe(4);
        });
    }

    [Fact]
    public async Task A_reason_or_status_in_use_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("we-inuse");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, _) = await AddWellAsync(b, "1");
            var reason = await ReasonAsync();
            var status = await ItemAsync(ListKind.EventStatus, "In progress");
            await Events.CreateAsync(well, new WellEventValues(WellEventCategory.Subsurface, "Rod part", reason, status));

            await Should.ThrowAsync<BusinessException>(() => Lists.DeleteItemAsync(reason));
            await Should.ThrowAsync<BusinessException>(() => Lists.DeleteItemAsync(status));
            await Lists.DeleteItemAsync(await ReasonAsync("Weather"));
        });
    }
}
