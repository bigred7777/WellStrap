using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Operators;

public class SetupAppServiceTests : WellsTestBase
{
    private IOperatorsAppService Operators => GetRequiredService<IOperatorsAppService>();
    private ILeasesAppService Leases => GetRequiredService<ILeasesAppService>();
    private IBatteriesAppService Batteries => GetRequiredService<IBatteriesAppService>();

    [Fact]
    public async Task Duplicate_operator_name_is_refused()
    {
        var tenant = await NewTenantAsync("setup-dupop");
        await InTenantAsync(tenant, async () =>
        {
            await Operators.CreateAsync(new SaveOperatorDto { Name = "Juniper Basin Oil" });
            var ex = await Should.ThrowAsync<BusinessException>(() =>
                Operators.CreateAsync(new SaveOperatorDto { Name = "juniper basin oil" }));
            ex.Code.ShouldBe("WellStrap:Operators:DuplicateName");
        });
    }

    [Fact]
    public async Task Lease_names_repeat_across_operators_but_not_within_one()
    {
        var tenant = await NewTenantAsync("setup-leases");
        await InTenantAsync(tenant, async () =>
        {
            var one = await Operators.CreateAsync(new SaveOperatorDto { Name = "One" });
            var two = await Operators.CreateAsync(new SaveOperatorDto { Name = "Two" });
            await Leases.CreateAsync(new SaveLeaseDto { OperatorId = one.Id, Name = "State A" });
            await Leases.CreateAsync(new SaveLeaseDto { OperatorId = two.Id, Name = "State A" });

            var ex = await Should.ThrowAsync<BusinessException>(() =>
                Leases.CreateAsync(new SaveLeaseDto { OperatorId = one.Id, Name = "State A" }));
            ex.Code.ShouldBe("WellStrap:Leases:DuplicateName");
            (await Leases.GetListAsync(two.Id)).Items.Single().OperatorName.ShouldBe("Two");
        });
    }

    [Fact]
    public async Task Operator_with_a_lease_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("setup-oplease");
        await InTenantAsync(tenant, async () =>
        {
            var op = await Operators.CreateAsync(new SaveOperatorDto { Name = "One" });
            await Leases.CreateAsync(new SaveLeaseDto { OperatorId = op.Id, Name = "State A" });
            var ex = await Should.ThrowAsync<BusinessException>(() => Operators.DeleteAsync(op.Id));
            ex.Code.ShouldBe("WellStrap:Operators:HasLeasesOrBatteries");
        });
    }

    [Fact]
    public async Task Operator_with_a_battery_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("setup-opbat");
        await InTenantAsync(tenant, async () =>
        {
            var op = await Operators.CreateAsync(new SaveOperatorDto { Name = "One" });
            await Batteries.CreateAsync(new SaveBatteryDto { OperatorId = op.Id, Name = "Central" });
            var ex = await Should.ThrowAsync<BusinessException>(() => Operators.DeleteAsync(op.Id));
            ex.Code.ShouldBe("WellStrap:Operators:HasLeasesOrBatteries");
        });
    }

    [Fact]
    public async Task Deleted_operator_name_can_be_used_again()
    {
        var tenant = await NewTenantAsync("setup-reuse");
        Guid first = default;
        await InTenantAsync(tenant, async () => first = (await Operators.CreateAsync(new SaveOperatorDto { Name = "One" })).Id);
        await InTenantAsync(tenant, () => Operators.DeleteAsync(first));
        await InTenantAsync(tenant, async () =>
        {
            var again = await Operators.CreateAsync(new SaveOperatorDto { Name = "One" });
            again.Id.ShouldNotBe(first);
        });
        await InTenantAsync(tenant, async () => (await Operators.GetListAsync()).Items.Count.ShouldBe(1));
    }

    [Fact]
    public async Task Renaming_an_operator_changes_the_name_shown_on_its_leases()
    {
        var tenant = await NewTenantAsync("setup-rename");
        Guid opId = default;
        await InTenantAsync(tenant, async () =>
        {
            opId = (await Operators.CreateAsync(new SaveOperatorDto { Name = "Before" })).Id;
            await Leases.CreateAsync(new SaveLeaseDto { OperatorId = opId, Name = "State A" });
        });
        await InTenantAsync(tenant, () => Operators.UpdateAsync(opId, new SaveOperatorDto { Name = "After" }));
        await InTenantAsync(tenant, async () =>
            (await Leases.GetListAsync()).Items.Single().OperatorName.ShouldBe("After"));
    }

    [Fact]
    public async Task Battery_name_is_unique_across_the_tenant()
    {
        var tenant = await NewTenantAsync("setup-bat");
        await InTenantAsync(tenant, async () =>
        {
            var one = await Operators.CreateAsync(new SaveOperatorDto { Name = "One" });
            var two = await Operators.CreateAsync(new SaveOperatorDto { Name = "Two" });
            await Batteries.CreateAsync(new SaveBatteryDto { OperatorId = one.Id, Name = "Central" });
            var ex = await Should.ThrowAsync<BusinessException>(() =>
                Batteries.CreateAsync(new SaveBatteryDto { OperatorId = two.Id, Name = "Central" }));
            ex.Code.ShouldBe("WellStrap:Batteries:DuplicateName");
        });
    }

    [Fact]
    public async Task Writes_without_the_setup_permission_are_refused()
    {
        var tenant = await NewTenantAsync("setup-perm");
        using (Permissions.Deny(WellStrapPermissions.Setup))
        {
            await InTenantAsync(tenant, async () =>
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() =>
                    Operators.CreateAsync(new SaveOperatorDto { Name = "One" }));
                (await Operators.GetListAsync()).Items.ShouldBeEmpty();
            });
        }
    }
}
