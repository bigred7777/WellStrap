using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.PermissionManagement;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Permissions;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Lists;

public class ListsAppServiceTests : WellsTestBase
{
    private IListsAppService Lists => GetRequiredService<IListsAppService>();

    [Fact]
    public async Task New_tenant_starts_with_the_default_lists()
    {
        var tenant = await NewTenantAsync("lists-defaults");
        await InTenantAsync(tenant, async () =>
        {
            var statuses = (await Lists.GetStatusesAsync()).Items;
            statuses.Select(x => x.Code).ShouldBe(new[] { "A", "SI", "TA", "PA", "SOLD" });
            statuses.Select(x => x.Name).ShouldBe(new[]
            {
                "Active", "Shut-in", "Temporarily abandoned", "Plugged and abandoned", "Sold"
            });
            statuses.Where(x => x.IsProducing).Select(x => x.Code).ShouldBe(new[] { "A" });
            statuses.Where(x => x.IncludeInAllocation).Select(x => x.Code).ShouldBe(new[] { "A", "SI", "TA" });

            var classes = (await Lists.GetClassesAsync()).Items;
            classes.Select(x => x.Code).ShouldBe(new[] { "OIL", "GAS", "WIW", "WDW", "WSW" });
            classes.Select(x => x.Name).ShouldBe(new[]
            {
                "Oil", "Gas", "Water injection", "Water disposal", "Water supply"
            });
            classes.Where(x => x.IsProducing).Select(x => x.Code).ShouldBe(new[] { "OIL", "GAS" });
            classes.Where(x => x.IsInjection).Select(x => x.Code).ShouldBe(new[] { "WIW", "WDW" });

            var lifts = (await Lists.GetLiftTypesAsync()).Items;
            lifts.Select(x => x.Code).ShouldBe(new[] { "FLOW", "ROD", "ESP", "GL", "PL", "PCP" });
            lifts.Select(x => x.Name).ShouldBe(new[]
            {
                "Flowing", "Rod pump", "ESP", "Gas lift", "Plunger lift", "Progressing cavity pump"
            });
        });
    }

    [Fact]
    public async Task Duplicate_name_in_the_same_list_is_refused()
    {
        var tenant = await NewTenantAsync("lists-dupname");
        await InTenantAsync(tenant, async () =>
        {
            await Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Foreman, Name = "Pat Lee" });
            var ex = await Should.ThrowAsync<BusinessException>(() =>
                Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Foreman, Name = " pat lee " }));
            ex.Code.ShouldBe("WellStrap:Lists:DuplicateName");
        });
    }

    [Fact]
    public async Task Same_name_in_two_different_lists_is_allowed()
    {
        var tenant = await NewTenantAsync("lists-twolists");
        await InTenantAsync(tenant, async () =>
        {
            await Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Foreman, Name = "Pat Lee" });
            await Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Engineer, Name = "Pat Lee" });
            (await Lists.GetItemsAsync(ListKind.Engineer)).Items.Single().Name.ShouldBe("Pat Lee");
        });
    }

    [Fact]
    public async Task Duplicate_status_code_is_refused()
    {
        var tenant = await NewTenantAsync("lists-dupcode");
        await InTenantAsync(tenant, async () =>
        {
            var ex = await Should.ThrowAsync<BusinessException>(() =>
                Lists.CreateStatusAsync(new SaveCompletionStatusDto { Code = "si", Name = "Idle" }));
            ex.Code.ShouldBe("WellStrap:Lists:DuplicateCode");
        });
    }

    [Fact]
    public async Task A_status_may_be_set_by_status_only_users_unless_unticked()
    {
        var tenant = await NewTenantAsync("lists-status-only");
        await InTenantAsync(tenant, async () =>
        {
            // The usual statuses start ticked.
            (await Lists.GetStatusesAsync()).Items.ShouldAllBe(x => x.StatusOnlyMaySet);

            // So does a new one, unless it is made without the tick.
            var open = await Lists.CreateStatusAsync(new SaveCompletionStatusDto { Code = "WO", Name = "Waiting on workover" });
            open.StatusOnlyMaySet.ShouldBeTrue();
            var closed = await Lists.CreateStatusAsync(new SaveCompletionStatusDto { Code = "DR", Name = "Drilling", StatusOnlyMaySet = false });
            closed.StatusOnlyMaySet.ShouldBeFalse();

            // The tick can be taken off and put back.
            var changed = await Lists.UpdateStatusAsync(open.Id, new SaveCompletionStatusDto { Code = "WO", Name = "Waiting on workover", StatusOnlyMaySet = false });
            changed.StatusOnlyMaySet.ShouldBeFalse();
            var listed = (await Lists.GetStatusesAsync()).Items;
            listed.Single(x => x.Id == open.Id).StatusOnlyMaySet.ShouldBeFalse();
            listed.Single(x => x.Code == "A").StatusOnlyMaySet.ShouldBeTrue();
        });

        // Read back from the database in a new unit of work: an unticked status was stored unticked.
        await InTenantAsync(tenant, async () =>
        {
            var stored = (await Lists.GetStatusesAsync()).Items;
            stored.Single(x => x.Code == "DR").StatusOnlyMaySet.ShouldBeFalse();
            stored.Single(x => x.Code == "WO").StatusOnlyMaySet.ShouldBeFalse();
            stored.Single(x => x.Code == "A").StatusOnlyMaySet.ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Inactive_entries_are_left_out_unless_asked_for()
    {
        var tenant = await NewTenantAsync("lists-inactive");
        await InTenantAsync(tenant, async () =>
        {
            await Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Route, Name = "North", IsActive = true });
            await Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Route, Name = "Old south", IsActive = false });

            (await Lists.GetItemsAsync(ListKind.Route)).Items.Select(x => x.Name).ShouldBe(new[] { "North" });
            (await Lists.GetItemsAsync(ListKind.Route, includeInactive: true)).Items.Count.ShouldBe(2);
        });
    }

    [Fact]
    public async Task Lists_of_one_tenant_are_not_visible_to_another()
    {
        var a = await NewTenantAsync("lists-iso-a");
        var b = await NewTenantAsync("lists-iso-b");
        await InTenantAsync(a, () => Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Field, Name = "Only in A" }));
        await InTenantAsync(b, async () =>
        {
            (await Lists.GetItemsAsync(ListKind.Field, true)).Items.ShouldBeEmpty();
            (await Lists.GetStatusesAsync()).Items.Count.ShouldBe(5);
        });
    }

    [Fact]
    public async Task Tenant_admin_role_holds_all_five_permissions()
    {
        var tenant = await NewTenantAsync("lists-perms");
        await InTenantAsync(tenant, async () =>
        {
            var grants = await GetRequiredService<IPermissionGrantRepository>()
                .GetListAsync("R", "admin");
            var names = grants.Select(x => x.Name).ToList();
            names.ShouldContain(WellStrapPermissions.Wells.Default);
            names.ShouldContain(WellStrapPermissions.Wells.Edit);
            names.ShouldContain(WellStrapPermissions.Wells.Delete);
            names.ShouldContain(WellStrapPermissions.Setup);
            names.ShouldContain(WellStrapPermissions.DemoData);
            names.ShouldNotContain(WellStrapPermissions.Tenants.Default);
        });
    }

    [Fact]
    public async Task Seeding_twice_does_not_duplicate_the_defaults()
    {
        var tenant = await NewTenantAsync("lists-reseed");
        await GetRequiredService<IDataSeeder>().SeedAsync(new DataSeedContext(tenant));
        await InTenantAsync(tenant, async () =>
        {
            (await Lists.GetStatusesAsync(true)).Items.Count.ShouldBe(5);
            (await Lists.GetClassesAsync(true)).Items.Count.ShouldBe(5);
            (await Lists.GetLiftTypesAsync(true)).Items.Count.ShouldBe(6);
        });
    }
}
