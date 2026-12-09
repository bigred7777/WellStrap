using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Identity;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Access;

public class UserAccessAppServiceTests : AccessTestBase
{
    private IUserAccessAppService Access => GetRequiredService<IUserAccessAppService>();

    private async Task<Guid> NewUserAsync(string name)
    {
        var user = new IdentityUser(Guid.NewGuid(), name, $"{name}@example.test", CurrentTenant.Id);
        await GetRequiredService<IIdentityUserRepository>().InsertAsync(user, autoSave: true);
        return user.Id;
    }

    private static UserAccessDto Limited(Action<UserAccessDto>? fill = null)
    {
        var dto = new UserAccessDto { IsLimited = true };
        fill?.Invoke(dto);
        return dto;
    }

    [Fact]
    public async Task Saving_replaces_a_users_access_and_reads_back()
    {
        var tenant = await NewTenantAsync("ua-save");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var user = await NewUserAsync("pumper");

            var fresh = await Access.GetAsync(user);
            fresh.UserId.ShouldBe(user);
            fresh.IsLimited.ShouldBeFalse();
            fresh.RouteIds.ShouldBeEmpty();

            await Access.UpdateAsync(user, Limited(x =>
            {
                x.RouteIds = new List<Guid> { b.RouteId, b.Route2Id, b.RouteId };
                x.ForemanIds = new List<Guid> { b.ForemanId };
                x.BatteryIds = new List<Guid> { b.BatteryId };
                x.LeaseIds = new List<Guid> { b.LeaseId };
                x.OperatorIds = new List<Guid> { b.OperatorId };
            }));
            var saved = await Access.GetAsync(user);
            saved.IsLimited.ShouldBeTrue();
            saved.RouteIds.OrderBy(x => x).ShouldBe(new[] { b.RouteId, b.Route2Id }.OrderBy(x => x));
            saved.ForemanIds.ShouldBe(new[] { b.ForemanId });
            saved.BatteryIds.ShouldBe(new[] { b.BatteryId });
            saved.LeaseIds.ShouldBe(new[] { b.LeaseId });
            saved.OperatorIds.ShouldBe(new[] { b.OperatorId });
            saved.SuperintendentIds.ShouldBeEmpty();

            // A second save replaces the first.
            await Access.UpdateAsync(user, Limited(x => x.RouteIds = new List<Guid> { b.Route2Id }));
            saved = await Access.GetAsync(user);
            saved.RouteIds.ShouldBe(new[] { b.Route2Id });
            saved.ForemanIds.ShouldBeEmpty();

            // Switched back to everything, the assignments sent are kept for next time.
            await Access.UpdateAsync(user, new UserAccessDto { IsLimited = false, RouteIds = new List<Guid> { b.Route2Id } });
            saved = await Access.GetAsync(user);
            saved.IsLimited.ShouldBeFalse();
            saved.RouteIds.ShouldBe(new[] { b.Route2Id });
            (await AsUserAsync(user, () => Scope.VisibleWellIdsAsync())).ShouldBeNull();
        });
    }

    [Fact]
    public async Task What_is_assigned_must_exist_in_this_tenant_and_be_of_its_kind()
    {
        var other = await NewTenantAsync("ua-kind-other");
        var foreign = Guid.Empty;
        await InTenantAsync(other, async () => foreign = (await SeedBasicsAsync()).RouteId);

        var tenant = await NewTenantAsync("ua-kind");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var user = await NewUserAsync("pumper");

            async Task Refused(Action<UserAccessDto> fill) =>
                (await Should.ThrowAsync<BusinessException>(() => Access.UpdateAsync(user, Limited(fill)))).Code.ShouldBe("WellStrap:Access:UnknownAssignment");

            await Refused(x => x.RouteIds = new List<Guid> { b.ForemanId });
            await Refused(x => x.ForemanIds = new List<Guid> { b.RouteId });
            await Refused(x => x.SuperintendentIds = new List<Guid> { b.ForemanId });
            await Refused(x => x.RouteIds = new List<Guid> { foreign });
            await Refused(x => x.BatteryIds = new List<Guid> { b.LeaseId });
            await Refused(x => x.LeaseIds = new List<Guid> { b.BatteryId });
            await Refused(x => x.OperatorIds = new List<Guid> { Guid.NewGuid() });
            (await Access.GetAsync(user)).IsLimited.ShouldBeFalse();

            await Should.ThrowAsync<EntityNotFoundException>(() => Access.GetAsync(Guid.NewGuid()));
            await Should.ThrowAsync<EntityNotFoundException>(() => Access.UpdateAsync(Guid.NewGuid(), Limited()));
        });
    }

    [Fact]
    public async Task Nobody_changes_their_own_access_and_managing_needs_the_permission_to_edit_users()
    {
        var tenant = await NewTenantAsync("ua-perm");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var admin = await NewUserAsync("boss");
            var user = await NewUserAsync("pumper");

            await AsUserAsync(admin, async () =>
            {
                (await Should.ThrowAsync<BusinessException>(() => Access.UpdateAsync(admin, Limited()))).Code.ShouldBe("WellStrap:Access:NotYourOwn");
                await Access.UpdateAsync(user, Limited(x => x.RouteIds = new List<Guid> { b.RouteId }));
            });

            using (Permissions.Deny(IdentityPermissions.Users.Update))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Access.GetListAsync());
                await Should.ThrowAsync<AbpAuthorizationException>(() => Access.GetAsync(user));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Access.UpdateAsync(user, Limited()));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Access.PreviewAsync(Limited()));

                // Anyone signed in may ask what they themselves are limited to.
                var mine = await AsUserAsync(user, () => Access.GetMineAsync());
                mine.IsLimited.ShouldBeTrue();
                mine.Assigned.Select(x => (x.Kind, x.Name)).ShouldBe(new[] { (AccessKind.Route, "Route A") });
            }

            (await AsUserAsync(admin, () => Access.GetMineAsync())).IsLimited.ShouldBeFalse();
            (await Access.GetMineAsync()).IsLimited.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task The_preview_counts_what_a_selection_reaches_and_mine_names_it()
    {
        var tenant = await NewTenantAsync("ua-preview");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            await AddWellAsync(b, "2");
            await AddWellAsync(b, "3", new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id), leaseId: b.Lease2Id);

            var all = await Access.PreviewAsync(new UserAccessDto { IsLimited = false, RouteIds = new List<Guid> { b.RouteId } });
            (all.Wells, all.Batteries).ShouldBe((3, 2));
            var none = await Access.PreviewAsync(Limited());
            (none.Wells, none.Batteries).ShouldBe((0, 0));
            var route = await Access.PreviewAsync(Limited(x => x.RouteIds = new List<Guid> { b.RouteId }));
            (route.Wells, route.Batteries).ShouldBe((2, 1));
            var both = await Access.PreviewAsync(Limited(x =>
            {
                x.RouteIds = new List<Guid> { b.RouteId };
                x.ForemanIds = new List<Guid> { b.Foreman2Id };
            }));
            (both.Wells, both.Batteries).ShouldBe((3, 2));
            // A preview saves nothing.
            (await Access.GetListAsync()).Items.ShouldBeEmpty();

            var user = await NewUserAsync("pumper");
            await Access.UpdateAsync(user, Limited(x =>
            {
                x.ForemanIds = new List<Guid> { b.Foreman2Id };
                x.RouteIds = new List<Guid> { b.Route2Id, b.RouteId };
                x.BatteryIds = new List<Guid> { b.BatteryId };
                x.LeaseIds = new List<Guid> { b.Lease2Id };
                x.OperatorIds = new List<Guid> { b.OperatorId };
            }));
            var mine = await AsUserAsync(user, () => Access.GetMineAsync());
            mine.Assigned.Select(x => (x.Kind, x.Name)).ShouldBe(new[]
            {
                (AccessKind.Operator, "Juniper Basin Oil"), (AccessKind.Lease, "Bluff Unit"), (AccessKind.Route, "Route A"), (AccessKind.Route, "Route B"),
                (AccessKind.Battery, "Arroyo Central"), (AccessKind.Foreman, "Lee Tran")
            });
        });
    }

    [Fact]
    public async Task The_list_has_the_limited_users_with_counts_by_kind()
    {
        var tenant = await NewTenantAsync("ua-list");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var one = await NewUserAsync("one");
            var two = await NewUserAsync("two");
            var three = await NewUserAsync("three");
            await Access.UpdateAsync(one, Limited(x =>
            {
                x.RouteIds = new List<Guid> { b.RouteId, b.Route2Id };
                x.ForemanIds = new List<Guid> { b.ForemanId };
            }));
            await Access.UpdateAsync(two, Limited());
            await Access.UpdateAsync(three, new UserAccessDto { IsLimited = false, RouteIds = new List<Guid> { b.RouteId } });

            var list = (await Access.GetListAsync()).Items.ToDictionary(x => x.UserId);
            list.Keys.OrderBy(x => x).ShouldBe(new[] { one, two }.OrderBy(x => x));
            (list[one].Routes, list[one].Foremen, list[one].Batteries, list[one].Leases, list[one].Operators, list[one].Superintendents).ShouldBe((2, 1, 0, 0, 0, 0));
            (list[two].Routes + list[two].Foremen).ShouldBe(0);
        });
    }

    [Fact]
    public async Task Deleting_what_is_assigned_removes_the_assignment_and_leaves_the_user_limited()
    {
        var tenant = await NewTenantAsync("ua-delete");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var lists = GetRequiredService<IListsAppService>();
            var super = (await lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Superintendent, Name = "Sam Reyes" })).Id;
            var op2 = await GetRequiredService<IOperatorsAppService>().CreateAsync(new SaveOperatorDto { Name = "Outside Partners" });
            var user = await NewUserAsync("pumper");
            await Access.UpdateAsync(user, Limited(x =>
            {
                x.RouteIds = new List<Guid> { b.RouteId, b.Route2Id };
                x.ForemanIds = new List<Guid> { b.ForemanId };
                x.SuperintendentIds = new List<Guid> { super };
                x.BatteryIds = new List<Guid> { b.BatteryId };
                x.LeaseIds = new List<Guid> { b.LeaseId };
                x.OperatorIds = new List<Guid> { op2.Id };
            }));

            await lists.DeleteItemAsync(b.RouteId);
            await lists.DeleteItemAsync(b.ForemanId);
            await lists.DeleteItemAsync(super);
            await GetRequiredService<IBatteriesAppService>().DeleteAsync(b.BatteryId);
            await GetRequiredService<ILeasesAppService>().DeleteAsync(b.LeaseId);
            await GetRequiredService<IOperatorsAppService>().DeleteAsync(op2.Id);

            var left = await Access.GetAsync(user);
            left.IsLimited.ShouldBeTrue();
            left.RouteIds.ShouldBe(new[] { b.Route2Id });
            (left.ForemanIds.Count + left.SuperintendentIds.Count + left.BatteryIds.Count + left.LeaseIds.Count + left.OperatorIds.Count).ShouldBe(0);
        });
    }
}
