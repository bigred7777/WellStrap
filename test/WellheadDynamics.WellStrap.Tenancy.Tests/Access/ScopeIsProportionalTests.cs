using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EntityFrameworkCore;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.EntityFrameworkCore;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Access;

/// <summary>
/// What a limited user's scope costs must follow what they are assigned, not the size of the tenant.
/// The tenant here has 30,000 wells with three history rows each; the tests count what is read.
/// </summary>
public class ScopeIsProportionalTests : AccessTestBase
{
    private const int Wells = 30_000;
    private const int OnRoute = 40;
    private const int OnLease = 25;
    private const int WellKind = 1, BoreKind = 2, CompletionKind = 3, FirstRowKind = 4, SecondRowKind = 5;

    private sealed record Big(Basics B, Guid OtherRouteId);

    /// <summary>
    /// Wells 1 to 40 are on route A today, having come from the other route. Wells 41 to 80 were on
    /// route A once and left. The last 25 are on the first lease; every other well is on the second.
    /// All but the first 40 flow to the second battery.
    /// </summary>
    private async Task<Big> GrowAsync()
    {
        var b = await SeedBasicsAsync();
        var elsewhere = new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id);
        var (well, completion) = await AddWellAsync(b, "T", elsewhere, leaseId: b.Lease2Id, effective: new DateOnly(2022, 1, 1));
        var row = completion.Assignments.Single();
        var db = await GetRequiredService<IDbContextProvider<WellStrapDbContext>>().GetDbContextAsync();
        await db.SaveChangesAsync();

        string Q(Guid id) => BigTenant.Quote(id);
        await BigTenant.CopyAsync(db, "WsWells", well.Id, 1, Wells, new Dictionary<string, string>
        {
            ["Id"] = BigTenant.IdSql(WellKind),
            ["WellNumber"] = "'G' || n.i",
            ["LeaseId"] = $"CASE WHEN n.i > {Wells - OnLease} THEN {Q(b.LeaseId)} ELSE {Q(b.Lease2Id)} END"
        });
        await BigTenant.CopyAsync(db, "WsWellbores", well.Wellbores.Single().Id, 1, Wells, new Dictionary<string, string>
        {
            ["Id"] = BigTenant.IdSql(BoreKind), ["WellId"] = BigTenant.IdSql(WellKind)
        });
        await BigTenant.CopyAsync(db, "WsCompletions", completion.Id, 1, Wells, new Dictionary<string, string>
        {
            ["Id"] = BigTenant.IdSql(CompletionKind), ["WellId"] = BigTenant.IdSql(WellKind), ["WellboreId"] = BigTenant.IdSql(BoreKind)
        });

        // The row in force today: route A and the first battery for the first forty, elsewhere for the rest.
        await BigTenant.CopyAsync(db, "WsCompletionAssignments", row.Id, 1, Wells, new Dictionary<string, string>
        {
            ["Id"] = BigTenant.IdSql(FirstRowKind + 2),
            ["CompletionId"] = BigTenant.IdSql(CompletionKind),
            ["RouteId"] = $"CASE WHEN n.i <= {OnRoute} THEN {Q(b.RouteId)} ELSE {Q(b.Route2Id)} END",
            ["BatteryId"] = $"CASE WHEN n.i <= {OnRoute} THEN {Q(b.BatteryId)} ELSE {Q(b.Battery2Id)} END"
        });
        // Two older rows each; wells 41 to 80 were on route A in the oldest.
        await BigTenant.CopyAsync(db, "WsCompletionAssignments", row.Id, 1, Wells, new Dictionary<string, string>
        {
            ["Id"] = BigTenant.IdSql(FirstRowKind),
            ["CompletionId"] = BigTenant.IdSql(CompletionKind),
            ["EffectiveDate"] = "'2020-01-01'",
            ["RouteId"] = $"CASE WHEN n.i > {OnRoute} AND n.i <= {2 * OnRoute} THEN {Q(b.RouteId)} ELSE {Q(b.Route2Id)} END"
        });
        await BigTenant.CopyAsync(db, "WsCompletionAssignments", row.Id, 1, Wells, new Dictionary<string, string>
        {
            ["Id"] = BigTenant.IdSql(SecondRowKind), ["CompletionId"] = BigTenant.IdSql(CompletionKind), ["EffectiveDate"] = "'2021-01-01'"
        });

        (await GetRequiredService<IRepository<CompletionAssignment, Guid>>().CountAsync()).ShouldBe((3 * Wells) + 1);
        return new Big(b, b.Route2Id);
    }

    private static Guid[] WellIds(int from, int to) => Enumerable.Range(from, to - from + 1).Select(x => BigTenant.Id(WellKind, x)).OrderBy(x => x).ToArray();

    [Fact]
    public async Task What_is_read_follows_what_the_user_is_assigned_not_the_size_of_the_tenant()
    {
        var tenant = await NewTenantAsync("big");
        await InTenantAsync(tenant, async () =>
        {
            var big = await GrowAsync();
            var b = big.B;

            // A route of forty wells.
            var route = Limited((AccessKind.Route, b.RouteId));
            HashSet<Guid>? wells = null, batteries = null;
            var read = await RowsRead.Count(async () =>
            {
                wells = await Scope.VisibleWellIdsAsync(route);
                batteries = await Scope.VisibleBatteryIdsAsync(route);
            });
            wells!.OrderBy(x => x).ShouldBe(WellIds(1, OnRoute));
            batteries!.ShouldBe(new[] { b.BatteryId });
            read.ShouldBeLessThanOrEqualTo(400, "a route of forty wells");

            // A lease of twenty-five wells, with none of the four assignment kinds.
            var lease = Limited((AccessKind.Lease, b.LeaseId));
            read = await RowsRead.Count(async () =>
            {
                wells = await Scope.VisibleWellIdsAsync(lease);
                batteries = await Scope.VisibleBatteryIdsAsync(lease);
            });
            wells!.OrderBy(x => x).ShouldBe(WellIds(Wells - OnLease + 1, Wells));
            batteries!.ShouldBe(new[] { b.Battery2Id });
            read.ShouldBeLessThanOrEqualTo(250, "a lease of twenty-five wells");

            // Nothing assigned reads nothing.
            (await RowsRead.Count(async () => (await Scope.VisibleWellIdsAsync(Limited()))!.ShouldBeEmpty())).ShouldBe(0);
        });
    }

    /// <summary>
    /// A measurement more than a test. A user who sees nearly the whole tenant still gets a list of
    /// every well id they see, and each query that uses it is handed that list. The figures are
    /// written to the test's output folder and recorded in the stage 18 design; the bounds only stop
    /// the cost from growing unnoticed.
    /// </summary>
    [Fact]
    public async Task A_user_who_sees_most_of_the_tenant()
    {
        var tenant = await NewTenantAsync("big-most");
        await InTenantAsync(tenant, async () =>
        {
            var big = await GrowAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Lease, big.B.Lease2Id));
            var seen = Wells - OnLease + 1;
            var lines = new List<string>();

            async Task MeasureAsync(string what, Func<Task> work, long atMost)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var read = await RowsRead.Count(() => AsUserAsync(user, work));
                lines.Add($"{what}: {read:N0} reads, {clock.ElapsedMilliseconds:N0} ms");
                read.ShouldBeLessThanOrEqualTo(atMost, what);
            }

            await MeasureAsync("scope alone", async () => (await Scope.VisibleWellIdsAsync())!.Count.ShouldBe(seen), seen + 50);
            await MeasureAsync("scope again", async () => (await Scope.VisibleWellIdsAsync())!.Count.ShouldBe(seen), 0);
            await MeasureAsync(
                "well list, first page",
                async () => (await GetRequiredService<IWellsAppService>().GetListAsync(new WellListInput())).TotalCount.ShouldBe(seen),
                2_000);
            // The well list report was measured once the same way (60,104 reads, 145 seconds on this test
            // database) and is left out here: it would add two and a half minutes to every run.

            await System.IO.File.WriteAllLinesAsync(System.IO.Path.Combine(AppContext.BaseDirectory, "stage-18-measure.txt"), lines);
        });
    }
}
