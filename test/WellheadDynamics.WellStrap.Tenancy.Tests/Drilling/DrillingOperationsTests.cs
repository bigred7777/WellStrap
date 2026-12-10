using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using WellheadDynamics.WellStrap.Drilling;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Tenancy.Access;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Drilling;

public class DrillingOperationsTests : AccessTestBase
{
    private IDrillingOperationsAppService Operations => GetRequiredService<IDrillingOperationsAppService>();
    private IJobCostListsAppService Lists => GetRequiredService<IJobCostListsAppService>();

    [Fact]
    public async Task A_new_tenant_has_the_default_operations()
    {
        var tenant = await NewTenantAsync("drl-ops");
        await InTenantAsync(tenant, async () =>
        {
            var items = (await Operations.GetListAsync()).Items;
            items.Count.ShouldBe(21);
            items.Take(3).Select(x => (x.Name, x.Code)).ShouldBe(new[] { ("Rig up and rig down", "01"), ("Drilling", "02"), ("Sliding", "03") });
            items.Last().Name.ShouldBe("Other");
            items.ShouldAllBe(x => x.IsActive && !x.InUse);
        });
    }

    [Fact]
    public async Task A_name_is_unique_whatever_its_case()
    {
        var tenant = await NewTenantAsync("drl-ops-names");
        await InTenantAsync(tenant, async () =>
        {
            var made = await Operations.CreateAsync(new SaveDrillingOperationDto { Name = " Milling ", Code = " 30 ", SortOrder = 300 });
            (made.Name, made.Code, made.IsActive).ShouldBe(("Milling", "30", true));

            (await Should.ThrowAsync<BusinessException>(() => Operations.CreateAsync(new SaveDrillingOperationDto { Name = "MILLING" })))
                .Code.ShouldBe("WellStrap:Drilling:DuplicateOperationName");
            (await Should.ThrowAsync<BusinessException>(() => Operations.UpdateAsync(made.Id, new SaveDrillingOperationDto { Name = "drilling" })))
                .Code.ShouldBe("WellStrap:Drilling:DuplicateOperationName");

            var changed = await Operations.UpdateAsync(made.Id, new SaveDrillingOperationDto { Name = "milling", IsActive = false });
            (changed.Name, changed.Code, changed.IsActive).ShouldBe(("milling", null, false));

            await Operations.DeleteAsync(made.Id);
            (await Operations.GetListAsync()).Items.ShouldNotContain(x => x.Id == made.Id);
        });
    }

    [Fact]
    public async Task Setup_is_needed_to_change_and_Wells_to_read()
    {
        var tenant = await NewTenantAsync("drl-ops-perm");
        await InTenantAsync(tenant, async () =>
        {
            var first = (await Operations.GetListAsync()).Items[0];
            using (Permissions.Deny(WellStrapPermissions.Setup))
            {
                (await Operations.GetListAsync()).Items.ShouldNotBeEmpty();
                await Should.ThrowAsync<AbpAuthorizationException>(() => Operations.CreateAsync(new SaveDrillingOperationDto { Name = "X" }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Operations.UpdateAsync(first.Id, new SaveDrillingOperationDto { Name = "X" }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Operations.DeleteAsync(first.Id));
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Operations.GetListAsync());
            }
        });
    }

    [Fact]
    public async Task An_expense_item_keeps_its_drilling_class_and_may_have_none()
    {
        var tenant = await NewTenantAsync("drl-class");
        await InTenantAsync(tenant, async () =>
        {
            (await Lists.GetExpenseItemsAsync()).Items.ShouldAllBe(x => x.DrillingClass == null);

            var made = await Lists.CreateExpenseItemAsync(new SaveExpenseItemDto { Name = "Casing", DrillingClass = DrillingClass.TangibleDrilling });
            made.DrillingClass.ShouldBe(DrillingClass.TangibleDrilling);
        });

        await InTenantAsync(tenant, async () =>
        {
            var item = (await Lists.GetExpenseItemsAsync()).Items.Single(x => x.Name == "Casing");
            item.DrillingClass.ShouldBe(DrillingClass.TangibleDrilling);

            (await Lists.UpdateExpenseItemAsync(item.Id, new SaveExpenseItemDto { Name = "Casing" })).DrillingClass.ShouldBeNull();
        });
    }
}
