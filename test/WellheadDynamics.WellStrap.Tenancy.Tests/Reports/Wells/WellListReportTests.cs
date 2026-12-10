using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports.Wells;

public class WellListReportTests : ReportTestBase
{
    [Fact]
    public async Task Wells_are_listed_lease_by_lease_in_well_number_order_with_how_they_stand_today()
    {
        var tenant = await NewTenantAsync("rw-list");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "10", api: "3001591234");
            await AddWellAsync(b, "2");
            var (_, moved) = await AddWellAsync(b, "1", new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id), leaseId: b.Lease2Id);
            await ChangeAsync(moved, 5, new AssignmentValues(b.ShutIn, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id));

            var result = await RunAsync("well-list");

            Lines(result).ShouldBe(new[]
            {
                "Arroyo State | 2 | Juniper Basin Oil | Active | Oil | Rod pump |  |  |  | Arroyo Central | Route A | Dana Ortiz | 1",
                "Arroyo State | 10 | Juniper Basin Oil | Active | Oil | Rod pump | 30-015-91234 |  |  | Arroyo Central | Route A | Dana Ortiz | 1",
                "Bluff Unit | 1 | Juniper Basin Oil | Shut-in | Oil | Rod pump |  |  |  | Bluff North | Route B | Lee Tran | 1"
            });
            result.RowCount.ShouldBe(3);
            result.Totals.ShouldBeNull();
            result.FiltersText.ShouldBe("");
            result.Info.Title.ShouldBe("Well list");
        });
    }

    [Fact]
    public async Task Each_standard_filter_narrows_the_list_and_is_said_in_words()
    {
        var tenant = await NewTenantAsync("rw-filters");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            await AddWellAsync(b, "2", new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id), leaseId: b.Lease2Id);

            async Task<string[]> Only(Action<RunReportDto> set) => (await RunAsync("well-list", set)).Groups.Select(x => x.Heading!).ToArray();

            (await Only(x => x.LeaseId = b.Lease2Id)).ShouldBe(new[] { "Bluff Unit" });
            (await Only(x => x.BatteryId = b.BatteryId)).ShouldBe(new[] { "Arroyo State" });
            (await Only(x => x.RouteId = b.Route2Id)).ShouldBe(new[] { "Bluff Unit" });
            (await Only(x => x.ForemanId = b.ForemanId)).ShouldBe(new[] { "Arroyo State" });
            (await Only(x => x.OperatorId = b.OperatorId)).ShouldBe(new[] { "Arroyo State", "Bluff Unit" });
            // Two filters must be met by the same completion.
            (await Only(x => { x.RouteId = b.RouteId; x.ForemanId = b.Foreman2Id; })).ShouldBeEmpty();
            // Nobody is a superintendent of these wells.
            (await Only(x => x.SuperintendentId = b.ForemanId)).ShouldBeEmpty();

            (await RunAsync("well-list", x => { x.RouteId = b.Route2Id; x.LeaseId = b.Lease2Id; })).FiltersText.ShouldBe("Lease: Bluff Unit · Route: Route B");
        });
    }

    [Fact]
    public async Task An_id_from_somewhere_else_finds_nothing_rather_than_failing()
    {
        var other = await NewTenantAsync("rw-other");
        Guid foreign = default;
        await InTenantAsync(other, async () => foreign = (await SeedBasicsAsync()).BatteryId);

        var tenant = await NewTenantAsync("rw-foreign");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");

            var result = await RunAsync("well-list", x => x.BatteryId = foreign);
            result.RowCount.ShouldBe(0);
            result.Groups.ShouldBeEmpty();
            result.FiltersText.ShouldBe("Battery: not found");
            (await RunAsync("well-list", x => x.LeaseId = Guid.NewGuid())).RowCount.ShouldBe(0);
        });
    }
}
