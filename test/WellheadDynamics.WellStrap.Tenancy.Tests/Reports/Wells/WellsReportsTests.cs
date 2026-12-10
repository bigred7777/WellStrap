using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports.Wells;

public class WellsReportsTests : ReportTestBase
{
    private static DateOnly D(int month, int day, int year = 2025) => new(year, month, day);

    private async Task<Guid> ItemAsync(ListKind kind, string name) =>
        (await GetRequiredService<IListsAppService>().CreateItemAsync(new SaveListItemDto { Kind = kind, Name = name })).Id;

    [Fact]
    public async Task Status_history_lists_every_row_of_every_completion_newest_first_within_the_well()
    {
        var tenant = await NewTenantAsync("rw-history");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (_, one) = await AddWellAsync(b, "1", effective: D(1, 1));
            await ChangeOnAsync(one, D(3, 20), On(b, b.ShutIn) with { Comments = "Waiting on workover." });
            await ChangeOnAsync(one, D(6, 2), On(b, b.Active, place: 2));
            await AddWellAsync(b, "2", effective: D(2, 10));

            var result = await RunAsync("well-status-history");

            result.Info.GroupLabel.ShouldBe("Well");
            Lines(result).ShouldBe(new[]
            {
                "Arroyo State # 1 | 2025-06-02 | Completion 1 | Active | Oil | Rod pump | Bluff North | Route B | Lee Tran |  |  | ",
                "Arroyo State # 1 | 2025-03-20 | Completion 1 | Shut-in | Oil | Rod pump | Arroyo Central | Route A | Dana Ortiz |  |  | Waiting on workover.",
                "Arroyo State # 1 | 2025-01-01 | Completion 1 | Active | Oil | Rod pump | Arroyo Central | Route A | Dana Ortiz |  |  | ",
                "Arroyo State # 2 | 2025-02-10 | Completion 1 | Active | Oil | Rod pump | Arroyo Central | Route A | Dana Ortiz |  |  | "
            });
        });
    }

    [Fact]
    public async Task Status_changes_are_the_rows_where_the_status_differs_from_the_row_before_inside_the_range()
    {
        var tenant = await NewTenantAsync("rw-changes");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var gas = (await GetRequiredService<IListsAppService>().GetLiftTypesAsync()).Items.First(x => x.Id != b.Rod);
            var (_, one) = await AddWellAsync(b, "1", effective: D(1, 1));
            await ChangeOnAsync(one, D(3, 20), On(b, b.ShutIn) with { Comments = "Waiting on workover." });
            // A change of route alone is not a change of status.
            await ChangeOnAsync(one, D(4, 5), On(b, b.ShutIn, place: 2));
            await ChangeOnAsync(one, D(6, 2), On(b, b.Active, place: 2, lift: gas.Id));
            // A well that first appears in the range changed from nothing.
            await AddWellAsync(b, "2", effective: D(3, 1));

            var result = await RunAsync("well-status-changes", x => { x.From = D(3, 1); x.To = D(6, 2); });

            Lines(result).ShouldBe(new[]
            {
                "2025-03-01 | Arroyo State | 2 | Completion 1 |  | Active |  | Rod pump | ",
                "2025-03-20 | Arroyo State | 1 | Completion 1 | Active | Shut-in | Rod pump | Rod pump | Waiting on workover.",
                $"2025-06-02 | Arroyo State | 1 | Completion 1 | Shut-in | Active | Rod pump | {gas.Name} | "
            });
            result.FiltersText.ShouldBe("Mar 1 to Jun 2, 2025");

            // Both ends are included; a day either side is not.
            (await RunAsync("well-status-changes", x => { x.From = D(3, 2); x.To = D(6, 1); })).RowCount.ShouldBe(1);
            // By route as it was on the day: well 1 was on Route A when it was shut in and on Route B when it came back.
            Column(await RunAsync("well-status-changes", x => { x.From = D(1, 1); x.To = D(12, 31); x.RouteId = b.Route2Id; }), "date").ShouldBe(new object?[] { D(6, 2) });
        });
    }

    [Fact]
    public async Task Assignment_changes_list_each_thing_that_changed_with_what_it_was_and_became()
    {
        var tenant = await NewTenantAsync("rw-assign");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var supt = await ItemAsync(ListKind.Superintendent, "Pat Vega");
            var engineer = await ItemAsync(ListKind.Engineer, "Sam Rhee");
            var (_, one) = await AddWellAsync(b, "1", effective: D(1, 1));
            // Status alone: nothing about where the well is or whose it is changed.
            await ChangeOnAsync(one, D(2, 1), On(b, b.ShutIn));
            await ChangeOnAsync(one, D(4, 5), On(b, b.ShutIn, place: 2, superintendent: supt));
            await ChangeOnAsync(one, D(5, 9), On(b, b.ShutIn, place: 2, superintendent: supt, engineer: engineer));

            var result = await RunAsync("assignment-changes", x => { x.From = D(1, 1); x.To = D(12, 31); });

            Lines(result).ShouldBe(new[]
            {
                "2025-04-05 | Arroyo State | 1 | Completion 1 | Battery | Arroyo Central | Bluff North",
                "2025-04-05 | Arroyo State | 1 | Completion 1 | Route | Route A | Route B",
                "2025-04-05 | Arroyo State | 1 | Completion 1 | Foreman | Dana Ortiz | Lee Tran",
                "2025-04-05 | Arroyo State | 1 | Completion 1 | Superintendent |  | Pat Vega",
                "2025-05-09 | Arroyo State | 1 | Completion 1 | Engineer |  | Sam Rhee"
            });

            // A route sees a well arrive and sees it leave.
            (await RunAsync("assignment-changes", x => { x.From = D(1, 1); x.To = D(12, 31); x.RouteId = b.RouteId; })).RowCount.ShouldBe(4);
            (await RunAsync("assignment-changes", x => { x.From = D(5, 1); x.To = D(12, 31); x.RouteId = b.RouteId; })).RowCount.ShouldBe(0);
        });
    }

    [Fact]
    public async Task Active_wells_by_month_counts_wells_in_a_producing_status_at_each_month_end()
    {
        var tenant = await NewTenantAsync("rw-active");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1", effective: D(1, 1, 2024));
            var (_, two) = await AddWellAsync(b, "2", effective: D(2, 10));
            await ChangeOnAsync(two, D(3, 20), On(b, b.ShutIn));
            var (_, three) = await AddWellAsync(b, "3", On(b, b.ShutIn, place: 2), leaseId: b.Lease2Id, effective: D(1, 1, 2024));
            await ChangeOnAsync(three, D(3, 5), On(b, b.Active, place: 2));

            var result = await RunAsync("active-wells-by-month", x => { x.From = D(1, 15); x.To = D(4, 2); });

            Lines(result).ShouldBe(new[] { "2025-01-01 | 1 | 0 | 0", "2025-02-01 | 2 | 1 | 0", "2025-03-01 | 2 | 1 | 1", "2025-04-01 | 2 | 0 | 0" });
            result.FiltersText.ShouldBe("Jan 2025 to Apr 2025");
            result.Totals.ShouldBeNull();
        });
    }

    [Fact]
    public async Task Active_wells_by_month_counts_only_what_the_user_can_see()
    {
        var tenant = await NewTenantAsync("rw-active-limited");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1", effective: D(1, 1, 2024));
            await AddWellAsync(b, "2", effective: D(1, 1, 2024));
            await AddWellAsync(b, "3", On(b, b.Active, place: 2), leaseId: b.Lease2Id, effective: D(1, 1, 2024));

            Column(await RunAsync("active-wells-by-month", x => { x.From = D(3, 1); x.To = D(3, 1); }), "active").ShouldBe(new object?[] { 3 });

            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));
            await AsUserAsync(user, async () =>
                Column(await RunAsync("active-wells-by-month", x => { x.From = D(3, 1); x.To = D(3, 1); }), "active").ShouldBe(new object?[] { 2 }));

            var nobody = Guid.NewGuid();
            await LimitAsync(nobody);
            await AsUserAsync(nobody, async () =>
                Column(await RunAsync("active-wells-by-month", x => { x.From = D(3, 1); x.To = D(3, 1); }), "active").ShouldBe(new object?[] { 0 }));
        });
    }

    [Fact]
    public async Task Driving_directions_list_each_wellbore_with_how_to_find_it()
    {
        var tenant = await NewTenantAsync("rw-directions");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, _) = await AddWellAsync(b, "1");
            var wells = GetRequiredService<IRepository<Well, Guid>>();
            var stored = await wells.GetAsync(well.Id);
            stored.County = "Eddy";
            var bore = stored.Wellbores.Single();
            bore.Name = "Original hole";
            bore.SetCoordinates(32.81234m, -104.05678m);
            bore.GeneralLocation = "4 mi NE of Loco Hills";
            bore.DrivingDirections = "Lease road north 1.2 mi; second cattle guard, east.";
            await wells.UpdateAsync(stored, autoSave: true);
            await AddWellAsync(b, "2");

            var result = await RunAsync("driving-directions");

            result.Info.GroupLabel.ShouldBe("Lease");
            Lines(result).ShouldBe(new[]
            {
                "Arroyo State | 1 | Wellbore 1 · Original hole | Eddy |  | 32.81234 | -104.05678 | 4 mi NE of Loco Hills | Lease road north 1.2 mi; second cattle guard, east.",
                "Arroyo State | 2 | Wellbore 1 |  |  |  |  |  | "
            });
        });
    }
}
