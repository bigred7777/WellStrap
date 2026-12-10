using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports;

public class ReportsAppServiceTests : ReportTestBase
{
    [Fact]
    public async Task The_list_is_by_group_then_title_and_says_what_each_report_takes()
    {
        var tenant = await NewTenantAsync("rp-list");
        await InTenantAsync(tenant, async () =>
        {
            var list = await Reports.GetListAsync();
            list.Select(x => (x.Group, x.Title)).ShouldBe(list.Select(x => (x.Group, x.Title)).OrderBy(x => x.Group).ThenBy(x => x.Title, StringComparer.OrdinalIgnoreCase));
            list.Select(x => x.Key).ShouldBeUnique();

            var wells = list.Single(x => x.Key == "well-list");
            wells.Group.ShouldBe(ReportGroup.Wells);
            wells.Dates.ShouldBe(ReportDates.None);
            wells.Filters.ShouldBe(new[] { "operator", "lease", "battery", "route", "foreman", "superintendent" });
            wells.Columns.First().Label.ShouldBe("Well");
            wells.Description.ShouldNotBeNullOrWhiteSpace();
        });
    }

    [Fact]
    public async Task Without_the_reports_permission_nothing_is_listed_and_nothing_runs()
    {
        var tenant = await NewTenantAsync("rp-perm");
        await InTenantAsync(tenant, async () =>
        {
            using (Permissions.Deny(WellStrapPermissions.Reports))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Reports.GetListAsync());
                await Should.ThrowAsync<AbpAuthorizationException>(() => RunAsync("well-list"));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Reports.GetChoicesAsync());
            }
        });
    }

    [Fact]
    public async Task A_report_needs_the_permission_for_its_data_too()
    {
        var tenant = await NewTenantAsync("rp-data");
        await InTenantAsync(tenant, async () =>
        {
            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                (await Reports.GetListAsync()).ShouldNotContain(x => x.Key == "well-list");
                await Should.ThrowAsync<AbpAuthorizationException>(() => RunAsync("well-list"));
            }
        });
    }

    [Fact]
    public async Task An_unknown_report_is_not_found()
    {
        var tenant = await NewTenantAsync("rp-unknown");
        await InTenantAsync(tenant, async () =>
        {
            await Should.ThrowAsync<EntityNotFoundException>(() => RunAsync("no-such-report"));
            await Should.ThrowAsync<EntityNotFoundException>(() => RunAsync("WELL-LIST"));
        });
    }

    [Fact]
    public async Task The_choices_are_what_the_caller_can_see()
    {
        var tenant = await NewTenantAsync("rp-choices");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            await AddWellAsync(b, "2", new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id), leaseId: b.Lease2Id);

            var all = await Reports.GetChoicesAsync();
            all.Leases.Select(x => x.Name).ShouldBe(new[] { "Arroyo State", "Bluff Unit" });
            all.Batteries.Select(x => x.Name).ShouldBe(new[] { "Arroyo Central", "Bluff North" });
            all.Routes.Select(x => x.Name).ShouldBe(new[] { "Route A", "Route B" });
            all.Foremen.Select(x => x.Name).ShouldBe(new[] { "Dana Ortiz", "Lee Tran" });
            all.Operators.Select(x => x.Name).ShouldBe(new[] { "Juniper Basin Oil" });

            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));
            await AsUserAsync(user, async () =>
            {
                var mine = await Reports.GetChoicesAsync();
                mine.Leases.Select(x => x.Name).ShouldBe(new[] { "Arroyo State" });
                mine.Batteries.Select(x => x.Name).ShouldBe(new[] { "Arroyo Central" });
                mine.Routes.Select(x => x.Name).ShouldBe(new[] { "Route A" });
                mine.Foremen.Select(x => x.Name).ShouldBe(new[] { "Dana Ortiz" });
            });
        });
    }

    [Fact]
    public async Task A_filter_the_caller_was_not_offered_is_not_named_back_to_them()
    {
        var tenant = await NewTenantAsync("rp-handsent");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            await AddWellAsync(b, "2", new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id), leaseId: b.Lease2Id);

            // Someone unlimited sees what they chose in words.
            (await RunAsync("well-list", x => { x.LeaseId = b.Lease2Id; x.BatteryId = b.Battery2Id; })).FiltersText.ShouldContain("Lease: Bluff Unit · Battery: Bluff North");

            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));
            await AsUserAsync(user, async () =>
            {
                // Ids sent by hand for a lease and a battery outside their access: no rows, and no names.
                var result = await RunAsync("well-list", x => { x.LeaseId = b.Lease2Id; x.BatteryId = b.Battery2Id; });
                result.RowCount.ShouldBe(0);
                result.FiltersText.ShouldNotContain("Bluff");
                result.FiltersText.ShouldContain("Lease: not found · Battery: not found");

                // Their own are named as usual.
                (await RunAsync("well-list", x => { x.LeaseId = b.LeaseId; x.BatteryId = b.BatteryId; })).FiltersText.ShouldContain("Lease: Arroyo State · Battery: Arroyo Central");
            });

            // A choice the report does not have is refused, not guessed at.
            (await Should.ThrowAsync<BusinessException>(() => RunAsync("rods-and-tubing", x => x.Option = "everything"))).Code.ShouldBe(ReportRunner.UnknownOption);
        });
    }
}
