using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Data;
using Volo.Abp.Validation;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Tenancy.Access;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.JobCosts;

public class JobCostListsTests : AccessTestBase
{
    private IJobCostListsAppService Lists => GetRequiredService<IJobCostListsAppService>();

    private async Task RefusedAsync(string code, Func<Task> action) =>
        (await Should.ThrowAsync<BusinessException>(action)).Code.ShouldBe($"WellStrap:JobCosts:{code}");

    [Fact]
    public async Task A_tenant_starts_with_expense_items_and_is_offered_them_only_once()
    {
        var tenant = await NewTenantAsync("jc-lists");
        Guid rig = default;
        await InTenantAsync(tenant, async () =>
        {
            var items = (await Lists.GetExpenseItemsAsync()).Items;
            items.Count.ShouldBe(20);
            items.Take(4).Select(x => x.Name).ShouldBe(new[] { "Rig time", "Downhole pump", "Rods", "Tubing" });
            items.Last().Name.ShouldBe("Other");
            items.ShouldAllBe(x => x.IsActive && !string.IsNullOrEmpty(x.Code));
            items.Select(x => x.Code).ShouldBeUnique();
            (await Lists.GetServiceCompaniesAsync()).Items.ShouldBeEmpty();

            rig = items[0].Id;
            await Lists.DeleteExpenseItemAsync(rig);
        });

        await GetRequiredService<IDataSeeder>().SeedAsync(new DataSeedContext(tenant));
        await InTenantAsync(tenant, async () =>
        {
            var items = (await Lists.GetExpenseItemsAsync(true)).Items;
            items.Count.ShouldBe(19);
            items.ShouldNotContain(x => x.Name == "Rig time");
        });
    }

    [Fact]
    public async Task Expense_items_are_kept_with_unique_names()
    {
        var tenant = await NewTenantAsync("jc-items");
        var other = await NewTenantAsync("jc-items-other");
        await InTenantAsync(tenant, async () =>
        {
            var made = await Lists.CreateExpenseItemAsync(new SaveExpenseItemDto { Name = " Coiled tubing ", Code = " 8362 ", IsActive = true, SortOrder = 500 });
            (made.Name, made.Code, made.IsActive).ShouldBe(("Coiled tubing", "8362", true));
            await RefusedAsync("DuplicateName", () => Lists.CreateExpenseItemAsync(new SaveExpenseItemDto { Name = "coiled TUBING", IsActive = true }));
            await RefusedAsync("DuplicateName", () => Lists.CreateExpenseItemAsync(new SaveExpenseItemDto { Name = "Rig time", IsActive = true }));

            var changed = await Lists.UpdateExpenseItemAsync(made.Id, new SaveExpenseItemDto { Name = "Coiled tubing unit", Code = null, IsActive = false, SortOrder = 500 });
            (changed.Name, changed.Code, changed.IsActive).ShouldBe(("Coiled tubing unit", null, false));
            // Its own name is not a duplicate of itself.
            await Lists.UpdateExpenseItemAsync(made.Id, new SaveExpenseItemDto { Name = "coiled tubing unit", IsActive = false, SortOrder = 500 });
            await RefusedAsync("DuplicateName", () => Lists.UpdateExpenseItemAsync(made.Id, new SaveExpenseItemDto { Name = "Rods", IsActive = true }));

            (await Lists.GetExpenseItemsAsync()).Items.ShouldNotContain(x => x.Id == made.Id);
            (await Lists.GetExpenseItemsAsync(true)).Items.Last().Id.ShouldBe(made.Id);

            await Should.ThrowAsync<AbpValidationException>(() => Lists.CreateExpenseItemAsync(new SaveExpenseItemDto { Name = "", IsActive = true }));
            await Should.ThrowAsync<AbpValidationException>(() => Lists.CreateExpenseItemAsync(new SaveExpenseItemDto { Name = new string('x', 81), IsActive = true }));

            await Lists.DeleteExpenseItemAsync(made.Id);
            (await Lists.GetExpenseItemsAsync(true)).Items.Count.ShouldBe(20);
        });

        // Another tenant may use the same name.
        await InTenantAsync(other, async () =>
            (await Lists.CreateExpenseItemAsync(new SaveExpenseItemDto { Name = "Coiled tubing", IsActive = true })).Name.ShouldBe("Coiled tubing"));
    }

    [Fact]
    public async Task Service_companies_are_kept_with_unique_names()
    {
        var tenant = await NewTenantAsync("jc-companies");
        await InTenantAsync(tenant, async () =>
        {
            var llano = await Lists.CreateServiceCompanyAsync(new SaveServiceCompanyDto
            {
                Name = " Llano Well Service ", ShortName = "Llano", VendorNumber = "V-10442", Phone = "(575) 555-0142", IsActive = true
            });
            (llano.Name, llano.ShortName, llano.VendorNumber, llano.Phone).ShouldBe(("Llano Well Service", "Llano", "V-10442", "(575) 555-0142"));
            await Lists.CreateServiceCompanyAsync(new SaveServiceCompanyDto { Name = "Permian Pump & Supply", IsActive = false });
            await RefusedAsync("DuplicateName", () => Lists.CreateServiceCompanyAsync(new SaveServiceCompanyDto { Name = "LLANO WELL SERVICE", IsActive = true }));

            (await Lists.GetServiceCompaniesAsync()).Items.Select(x => x.Name).ShouldBe(new[] { "Llano Well Service" });
            (await Lists.GetServiceCompaniesAsync(true)).Items.Select(x => x.Name).ShouldBe(new[] { "Llano Well Service", "Permian Pump & Supply" });

            var changed = await Lists.UpdateServiceCompanyAsync(llano.Id, new SaveServiceCompanyDto { Name = "Llano Well Service Inc", ShortName = " ", IsActive = true });
            (changed.Name, changed.ShortName, changed.VendorNumber).ShouldBe(("Llano Well Service Inc", null, null));
            await Lists.DeleteServiceCompanyAsync(llano.Id);
            (await Lists.GetServiceCompaniesAsync(true)).Items.Count.ShouldBe(1);
        });
    }

    [Fact]
    public async Task Reading_the_lists_needs_wells_and_changing_them_needs_setup()
    {
        var tenant = await NewTenantAsync("jc-perm");
        await InTenantAsync(tenant, async () =>
        {
            var id = (await Lists.GetExpenseItemsAsync()).Items[0].Id;
            using (Permissions.Deny(WellStrapPermissions.Setup))
            {
                (await Lists.GetExpenseItemsAsync()).Items.ShouldNotBeEmpty();
                await Lists.GetServiceCompaniesAsync();
                await Should.ThrowAsync<AbpAuthorizationException>(() => Lists.CreateExpenseItemAsync(new SaveExpenseItemDto { Name = "x", IsActive = true }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Lists.UpdateExpenseItemAsync(id, new SaveExpenseItemDto { Name = "x", IsActive = true }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Lists.DeleteExpenseItemAsync(id));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Lists.CreateServiceCompanyAsync(new SaveServiceCompanyDto { Name = "x", IsActive = true }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Lists.DeleteServiceCompanyAsync(Guid.NewGuid()));
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Lists.GetExpenseItemsAsync());
                await Should.ThrowAsync<AbpAuthorizationException>(() => Lists.GetServiceCompaniesAsync());
            }
        });
    }
}
