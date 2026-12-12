using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Access;

/// <summary>
/// A request works its scope out once, however often it asks, and works it out again as soon as it
/// saves a change to anything the scope comes from. One unit of work here stands for one request.
/// </summary>
public class ScopeOncePerRequestTests : AccessTestBase
{
    private sealed record Field(Basics B, Well One, Completion OneC, Well Two);

    /// <summary>Well 1 is on route A and battery 1; well 2 on route B and battery 2.</summary>
    private async Task<Field> SeedAsync()
    {
        var b = await SeedBasicsAsync();
        var (one, oneC) = await AddWellAsync(b, "1");
        var (two, _) = await AddWellAsync(b, "2", new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id));
        return new Field(b, one, oneC, two);
    }

    private Task<long> AskAsync(Guid user) => RowsRead.Count(() => AsUserAsync(user, async () =>
    {
        await Scope.VisibleWellIdsAsync();
        await Scope.VisibleBatteryIdsAsync();
        await Scope.CanSeeWellAsync(Guid.NewGuid());
        await Scope.CurrentAsync();
    }));

    private async Task<Guid[]> WellsAsync(Guid user) => (await AsUserAsync(user, () => Scope.VisibleWellIdsAsync()))!.OrderBy(x => x).ToArray();

    [Fact]
    public async Task Asking_again_in_one_unit_of_work_reads_nothing()
    {
        var tenant = await NewTenantAsync("once");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, f.B.RouteId));

            (await AskAsync(user)).ShouldBeGreaterThan(0);
            (await AskAsync(user)).ShouldBe(0);
            (await WellsAsync(user)).ShouldBe(new[] { f.One.Id });
            (await RowsRead.Count(() => AsUserAsync(user, () => Scope.VisibleLeaseIdsAsync()))).ShouldBeLessThanOrEqualTo(4, "only the leases of the seen wells, and the tenant's own row that opening a table reads");

            // Someone who is not limited is looked up once too.
            var free = Guid.NewGuid();
            await AskAsync(free);
            (await AskAsync(free)).ShouldBe(0);
            (await AsUserAsync(free, () => Scope.VisibleWellIdsAsync())).ShouldBeNull();
        });
    }

    [Fact]
    public async Task The_next_unit_of_work_starts_afresh()
    {
        var tenant = await NewTenantAsync("once-next");
        var user = Guid.NewGuid();
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            await LimitAsync(user, (AccessKind.Route, f.B.RouteId));
            await AskAsync(user);
        });
        await InTenantAsync(tenant, async () => (await AskAsync(user)).ShouldBeGreaterThan(0));
    }

    [Fact]
    public async Task A_saved_change_to_what_the_user_is_assigned_is_seen_by_the_next_ask()
    {
        var tenant = await NewTenantAsync("once-assign");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, f.B.RouteId));
            (await WellsAsync(user)).ShouldBe(new[] { f.One.Id });

            await LimitAsync(user, (AccessKind.Route, f.B.Route2Id));
            (await WellsAsync(user)).ShouldBe(new[] { f.Two.Id });

            // Switched back to everything, in the same unit of work.
            var users = GetRequiredService<IRepository<UserAccess, Guid>>();
            var access = await users.GetAsync(x => x.UserId == user);
            access.IsLimited = false;
            await users.UpdateAsync(access, autoSave: true);
            (await AsUserAsync(user, () => Scope.VisibleWellIdsAsync())).ShouldBeNull();
        });
    }

    [Fact]
    public async Task A_saved_change_to_a_well_or_its_history_is_seen_by_the_next_ask()
    {
        var tenant = await NewTenantAsync("once-history");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var b = f.B;
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));
            (await WellsAsync(user)).ShouldBe(new[] { f.One.Id });

            // The well leaves the user's route.
            await ChangeAsync(await CompletionAsync(f.OneC.Id), 1, b.ActiveValues with { RouteId = b.Route2Id });
            (await WellsAsync(user)).ShouldBeEmpty();

            // A new well on the user's route.
            var (three, _) = await AddWellAsync(b, "3");
            (await WellsAsync(user)).ShouldBe(new[] { three.Id });

            // A battery put on the user's route.
            (await AsUserAsync(user, () => Scope.CanSeeBatteryAsync(b.Battery2Id))).ShouldBeFalse();
            var batteries = GetRequiredService<IRepository<Battery, Guid>>();
            var battery = await batteries.GetAsync(b.Battery2Id);
            battery.RouteId = b.RouteId;
            await batteries.UpdateAsync(battery, autoSave: true);
            (await AsUserAsync(user, () => Scope.CanSeeBatteryAsync(b.Battery2Id))).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task A_saved_change_to_something_else_keeps_the_answer()
    {
        var tenant = await NewTenantAsync("once-else");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, f.B.RouteId));
            await AskAsync(user);

            var operators = GetRequiredService<IRepository<Operator, Guid>>();
            var op = await operators.GetAsync(f.B.OperatorId);
            op.SetName("Renamed");
            await operators.UpdateAsync(op, autoSave: true);

            (await AskAsync(user)).ShouldBe(0);
        });
    }

    [Fact]
    public async Task Each_user_has_their_own_and_a_selection_handed_in_is_never_kept()
    {
        var tenant = await NewTenantAsync("once-users");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var a = Guid.NewGuid();
            var other = Guid.NewGuid();
            await LimitAsync(a, (AccessKind.Route, f.B.RouteId));
            await LimitAsync(other, (AccessKind.Route, f.B.Route2Id));

            (await WellsAsync(a)).ShouldBe(new[] { f.One.Id });
            (await WellsAsync(other)).ShouldBe(new[] { f.Two.Id });
            (await WellsAsync(a)).ShouldBe(new[] { f.One.Id });

            // An administrator previewing someone else's assignments: worked out every time, and not mistaken for their own.
            var preview = Limited((AccessKind.Route, f.B.Route2Id));
            (await RowsRead.Count(() => AsUserAsync(a, () => Scope.VisibleWellIdsAsync(preview)))).ShouldBeGreaterThan(0);
            (await RowsRead.Count(() => AsUserAsync(a, () => Scope.VisibleWellIdsAsync(preview)))).ShouldBeGreaterThan(0);
            (await AsUserAsync(a, () => Scope.VisibleWellIdsAsync(preview)))!.ShouldBe(new[] { f.Two.Id });
            (await WellsAsync(a)).ShouldBe(new[] { f.One.Id });
        });
    }

    [Fact]
    public async Task The_kept_answer_cannot_be_changed_by_whoever_was_handed_it()
    {
        var tenant = await NewTenantAsync("once-copy");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, f.B.RouteId));

            var first = await AsUserAsync(user, () => Scope.VisibleWellIdsAsync());
            first!.Add(f.Two.Id);
            (await WellsAsync(user)).ShouldBe(new[] { f.One.Id });
        });
    }
}
