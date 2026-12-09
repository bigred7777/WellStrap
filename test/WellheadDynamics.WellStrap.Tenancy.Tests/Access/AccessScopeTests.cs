using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Access;

public class AccessScopeTests : AccessTestBase
{
    private sealed record Field(
        Basics B, Guid Operator2Id, Guid Lease3Id, Guid Battery3Id, Guid SuperId, Guid Super2Id,
        Well One, Well Two, Well Three, Well Other, Completion OneC, Completion TwoC, Completion ThreeC, Completion OtherC);

    /// <summary>
    /// One: lease 1, battery 1, foreman 1, route A, superintendent 1. Two: lease 1, battery 2, foreman 2, route B.
    /// Three: lease 2, battery 2, foreman 1, route B. Other: another operator's lease, battery 3, no people.
    /// Battery 1 is on route A; battery 3 belongs to the other operator.
    /// </summary>
    private async Task<Field> SeedAsync()
    {
        var b = await SeedBasicsAsync();
        var lists = GetRequiredService<IListsAppService>();
        var super = (await lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Superintendent, Name = "Sam Reyes" })).Id;
        var super2 = (await lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Superintendent, Name = "Ana Bell" })).Id;
        var op2 = await GetRequiredService<IOperatorsAppService>().CreateAsync(new SaveOperatorDto { Name = "Outside Partners" });
        var lease3 = await GetRequiredService<ILeasesAppService>().CreateAsync(new SaveLeaseDto { OperatorId = op2.Id, Name = "Far Field" });
        var battery3 = await GetRequiredService<IBatteriesAppService>().CreateAsync(new SaveBatteryDto { OperatorId = op2.Id, Name = "Far Battery" });
        var batteries = GetRequiredService<IRepository<Battery, Guid>>();
        var battery1 = await batteries.GetAsync(b.BatteryId);
        battery1.RouteId = b.RouteId;
        await batteries.UpdateAsync(battery1, autoSave: true);

        var (one, oneC) = await AddWellAsync(b, "1", b.ActiveValues with { SuperintendentId = super });
        var (two, twoC) = await AddWellAsync(b, "2", new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id));
        var (three, threeC) = await AddWellAsync(
            b, "3", new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.ForemanId, RouteId: b.Route2Id), leaseId: b.Lease2Id);
        var (other, otherC) = await AddWellAsync(b, "9", new AssignmentValues(b.Active, b.Oil, b.Rod, battery3.Id), leaseId: lease3.Id);
        return new Field(b, op2.Id, lease3.Id, battery3.Id, super, super2, one, two, three, other, oneC, twoC, threeC, otherC);
    }

    private async Task<(Guid[] Wells, Guid[] Batteries)> SeenAsync(Guid userId)
    {
        var wells = await AsUserAsync(userId, () => Scope.VisibleWellIdsAsync());
        var batteries = await AsUserAsync(userId, () => Scope.VisibleBatteryIdsAsync());
        wells.ShouldNotBeNull();
        batteries.ShouldNotBeNull();
        return (wells.OrderBy(x => x).ToArray(), batteries.OrderBy(x => x).ToArray());
    }

    private static Guid[] Ids(params Guid[] ids) => ids.OrderBy(x => x).ToArray();

    [Fact]
    public async Task No_current_user_and_an_unlimited_user_see_everything()
    {
        var tenant = await NewTenantAsync("acc-all");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            (await Scope.VisibleWellIdsAsync()).ShouldBeNull();
            (await Scope.VisibleBatteryIdsAsync()).ShouldBeNull();
            (await Scope.WellAsync(f.Other.Id)).Id.ShouldBe(f.Other.Id);

            var user = Guid.NewGuid();
            await AsUserAsync(user, async () =>
            {
                (await Scope.CurrentAsync()).IsLimited.ShouldBeFalse();
                (await Scope.VisibleWellIdsAsync()).ShouldBeNull();
                (await Scope.VisibleBatteryIdsAsync()).ShouldBeNull();
                (await Scope.CanSeeWellAsync(f.Other.Id)).ShouldBeTrue();
                (await Scope.BatteryAsync(f.Battery3Id)).Id.ShouldBe(f.Battery3Id);
            });

            // An id that does not exist is not found for anyone.
            await Should.ThrowAsync<EntityNotFoundException>(() => Scope.WellAsync(Guid.NewGuid()));
            await Should.ThrowAsync<EntityNotFoundException>(() => Scope.BatteryAsync(Guid.NewGuid()));
        });
    }

    [Fact]
    public async Task Limited_with_nothing_assigned_sees_nothing()
    {
        var tenant = await NewTenantAsync("acc-none");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user);

            var (wells, batteries) = await SeenAsync(user);
            wells.ShouldBeEmpty();
            batteries.ShouldBeEmpty();
            await AsUserAsync(user, async () =>
            {
                (await Scope.CurrentAsync()).IsLimited.ShouldBeTrue();
                (await Scope.CanSeeWellAsync(f.One.Id)).ShouldBeFalse();
                (await Scope.CanSeeBatteryAsync(f.B.BatteryId)).ShouldBeFalse();
                await Should.ThrowAsync<EntityNotFoundException>(() => Scope.WellAsync(f.One.Id));
                await Should.ThrowAsync<EntityNotFoundException>(() => Scope.BatteryAsync(f.B.BatteryId));
            });
        });
    }

    [Theory]
    [InlineData(AccessKind.Operator)]
    [InlineData(AccessKind.Lease)]
    [InlineData(AccessKind.Route)]
    [InlineData(AccessKind.Battery)]
    [InlineData(AccessKind.Foreman)]
    [InlineData(AccessKind.Superintendent)]
    public async Task Each_kind_reaches_its_wells(AccessKind kind)
    {
        var tenant = await NewTenantAsync($"acc-kind-{(int)kind}");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            var (target, wells) = kind switch
            {
                AccessKind.Operator => (f.B.OperatorId, Ids(f.One.Id, f.Two.Id, f.Three.Id)),
                AccessKind.Lease => (f.B.LeaseId, Ids(f.One.Id, f.Two.Id)),
                AccessKind.Route => (f.B.Route2Id, Ids(f.Two.Id, f.Three.Id)),
                AccessKind.Battery => (f.B.Battery2Id, Ids(f.Two.Id, f.Three.Id)),
                AccessKind.Foreman => (f.B.ForemanId, Ids(f.One.Id, f.Three.Id)),
                _ => (f.SuperId, Ids(f.One.Id))
            };
            await LimitAsync(user, (kind, target));

            (await SeenAsync(user)).Wells.ShouldBe(wells);
            await AsUserAsync(user, async () =>
            {
                (await Scope.WellAsync(wells[0])).Id.ShouldBe(wells[0]);
                await Should.ThrowAsync<EntityNotFoundException>(() => Scope.WellAsync(f.Other.Id));
            });
        });
    }

    [Fact]
    public async Task Assignments_add_up_and_one_that_reaches_nothing_adds_nothing()
    {
        var tenant = await NewTenantAsync("acc-union");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Superintendent, f.SuperId), (AccessKind.Lease, f.Lease3Id), (AccessKind.Superintendent, f.Super2Id));
            (await SeenAsync(user)).Wells.ShouldBe(Ids(f.One.Id, f.Other.Id));
        });
    }

    [Fact]
    public async Task A_well_is_in_when_any_completion_matches_today()
    {
        var tenant = await NewTenantAsync("acc-two");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            // A second completion of well One, on route B with the other foreman.
            var second = await GetRequiredService<CompletionManager>().CreateAsync(
                f.One, f.One.Wellbores.First().Id, null, new DateOnly(2024, 6, 1),
                new AssignmentValues(f.B.Active, f.B.Oil, f.B.Rod, f.B.Battery2Id, ForemanId: f.B.Foreman2Id, RouteId: f.B.Route2Id));
            await GetRequiredService<IRepository<Completion, Guid>>().InsertAsync(second, autoSave: true);

            var a = Guid.NewGuid();
            var b = Guid.NewGuid();
            await LimitAsync(a, (AccessKind.Route, f.B.RouteId));
            await LimitAsync(b, (AccessKind.Foreman, f.B.Foreman2Id));
            (await SeenAsync(a)).Wells.ShouldBe(Ids(f.One.Id));
            (await SeenAsync(b)).Wells.ShouldBe(Ids(f.One.Id, f.Two.Id));
        });
    }

    [Fact]
    public async Task Only_the_assignment_in_force_today_counts()
    {
        var tenant = await NewTenantAsync("acc-today");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var routeA = Guid.NewGuid();
            var routeB = Guid.NewGuid();
            await LimitAsync(routeA, (AccessKind.Route, f.B.RouteId));
            await LimitAsync(routeB, (AccessKind.Route, f.B.Route2Id));
            (await SeenAsync(routeA)).Wells.ShouldBe(Ids(f.One.Id));

            // (A change cannot be dated in the future, so "today or earlier" is every row there is.)
            // Dated yesterday, it has: the old route loses the well, history and all.
            await ChangeAsync(await CompletionAsync(f.OneC.Id), 1, f.B.ActiveValues with { RouteId = f.B.Route2Id });
            (await SeenAsync(routeA)).Wells.ShouldBeEmpty();
            (await SeenAsync(routeB)).Wells.ShouldBe(Ids(f.One.Id, f.Two.Id, f.Three.Id));

            // Dated today counts today.
            await ChangeAsync(await CompletionAsync(f.TwoC.Id), 0, new AssignmentValues(f.B.Active, f.B.Oil, f.B.Rod, f.B.Battery2Id, RouteId: f.B.RouteId));
            (await SeenAsync(routeA)).Wells.ShouldBe(Ids(f.Two.Id));
        });
    }

    [Fact]
    public async Task A_well_without_completions_is_reached_only_by_lease_or_operator()
    {
        var tenant = await NewTenantAsync("acc-bare");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var bare = await GetRequiredService<WellManager>().CreateAsync(f.B.Lease2Id, "77", null);
            await GetRequiredService<IRepository<Well, Guid>>().InsertAsync(bare, autoSave: true);

            var byLease = Guid.NewGuid();
            var byOperator = Guid.NewGuid();
            var byRoute = Guid.NewGuid();
            await LimitAsync(byLease, (AccessKind.Lease, f.B.Lease2Id));
            await LimitAsync(byOperator, (AccessKind.Operator, f.B.OperatorId));
            await LimitAsync(byRoute, (AccessKind.Route, f.B.Route2Id), (AccessKind.Route, f.B.RouteId));
            (await SeenAsync(byLease)).Wells.ShouldContain(bare.Id);
            (await SeenAsync(byOperator)).Wells.ShouldContain(bare.Id);
            (await SeenAsync(byRoute)).Wells.ShouldNotContain(bare.Id);
        });
    }

    [Fact]
    public async Task A_shut_in_well_stays_with_its_last_assignment()
    {
        var tenant = await NewTenantAsync("acc-si");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, f.B.RouteId));
            await ChangeAsync(f.OneC, 5, f.B.ActiveValues with { StatusId = f.B.ShutIn });
            (await SeenAsync(user)).Wells.ShouldBe(Ids(f.One.Id));
        });
    }

    [Fact]
    public async Task Batteries_are_reached_four_ways()
    {
        var tenant = await NewTenantAsync("acc-bat");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var direct = Guid.NewGuid();
            var byRoute = Guid.NewGuid();
            var byOperator = Guid.NewGuid();
            var byWell = Guid.NewGuid();
            var byLease = Guid.NewGuid();
            await LimitAsync(direct, (AccessKind.Battery, f.Battery3Id));
            await LimitAsync(byRoute, (AccessKind.Route, f.B.RouteId));
            await LimitAsync(byOperator, (AccessKind.Operator, f.Operator2Id));
            await LimitAsync(byWell, (AccessKind.Foreman, f.B.Foreman2Id));
            await LimitAsync(byLease, (AccessKind.Lease, f.B.LeaseId));

            (await SeenAsync(direct)).Batteries.ShouldBe(Ids(f.Battery3Id));
            // Battery 1 is on route A itself, and well One on route A flows to it.
            (await SeenAsync(byRoute)).Batteries.ShouldBe(Ids(f.B.BatteryId));
            (await SeenAsync(byOperator)).Batteries.ShouldBe(Ids(f.Battery3Id));
            // The foreman's well Two flows to battery 2: batteries carry no foreman of their own.
            (await SeenAsync(byWell)).Batteries.ShouldBe(Ids(f.B.Battery2Id));
            // Lease 1's wells flow to batteries 1 and 2.
            (await SeenAsync(byLease)).Batteries.ShouldBe(Ids(f.B.BatteryId, f.B.Battery2Id));

            await AsUserAsync(byWell, async () =>
            {
                (await Scope.BatteryAsync(f.B.Battery2Id)).Id.ShouldBe(f.B.Battery2Id);
                await Should.ThrowAsync<EntityNotFoundException>(() => Scope.BatteryAsync(f.B.BatteryId));
            });
        });
    }

    [Fact]
    public async Task What_a_well_would_be_is_judged_without_saving_it()
    {
        var tenant = await NewTenantAsync("acc-would");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, f.B.RouteId));
            await AsUserAsync(user, async () =>
            {
                (await Scope.WouldSeeAsync(f.One, new[] { f.OneC })).ShouldBeTrue();
                (await Scope.WouldSeeAsync(f.Two, new[] { f.TwoC })).ShouldBeFalse();
                (await Scope.WouldSeeAsync(f.Two, Array.Empty<Completion>())).ShouldBeFalse();
            });
            (await Scope.WouldSeeAsync(f.Two, new[] { f.TwoC })).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Switching_back_to_everything_keeps_the_assignments()
    {
        var tenant = await NewTenantAsync("acc-switch");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, f.B.RouteId));
            var rows = GetRequiredService<IRepository<UserAccess, Guid>>();
            var access = await rows.GetAsync(x => x.UserId == user);
            access.IsLimited = false;
            await rows.UpdateAsync(access, autoSave: true);

            await AsUserAsync(user, async () => (await Scope.VisibleWellIdsAsync()).ShouldBeNull());
            var kept = await Scope.OfUserAsync(user);
            kept.IsLimited.ShouldBeFalse();
            kept.Assigned[AccessKind.Route].ShouldBe(new[] { f.B.RouteId });
        });
    }

    [Theory]
    [InlineData(TenantTier.Shared)]
    [InlineData(TenantTier.Dedicated)]
    public async Task Assignments_of_one_tenant_are_invisible_to_another_on_both_tiers(TenantTier tier)
    {
        var one = await NewTenantAsync($"acc-iso-a-{tier}".ToLowerInvariant(), tier);
        var two = await NewTenantAsync($"acc-iso-b-{tier}".ToLowerInvariant(), tier);
        var user = Guid.NewGuid();
        await InTenantAsync(one, async () =>
        {
            var f = await SeedAsync();
            await LimitAsync(user, (AccessKind.Route, f.B.RouteId));
            (await SeenAsync(user)).Wells.Length.ShouldBe(1);
        });
        await InTenantAsync(two, async () =>
        {
            await SeedAsync();
            // The same user id is not limited here.
            await AsUserAsync(user, async () => (await Scope.VisibleWellIdsAsync()).ShouldBeNull());
            (await GetRequiredService<IRepository<UserAccessAssignment, Guid>>().GetCountAsync()).ShouldBe(0);
        });
    }
}
