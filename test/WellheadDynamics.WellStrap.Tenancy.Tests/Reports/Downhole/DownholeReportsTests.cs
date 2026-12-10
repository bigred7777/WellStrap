using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports.Downhole;

public class DownholeReportsTests : ReportTestBase
{
    private static readonly DateOnly Before = new(2024, 5, 1);

    [Fact]
    public async Task Wellbore_and_perforations_shows_depths_and_each_interval_as_it_stood_on_the_date()
    {
        var tenant = await NewTenantAsync("rd-perfs");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            await SeedDownholeAsync(well, completion);
            await AddWellAsync(b, "2");

            var today = await RunAsync("wellbore-and-perforations");
            Lines(today).ShouldBe(new[]
            {
                "Arroyo State # 1 | Wellbore 1 | 6240 | 6180 | Completion 1 | 5990 | 6040 | 4 | Open | 2019-08-20 | ",
                "Arroyo State # 1 | Wellbore 1 | 6240 | 6180 | Completion 1 | 6075 | 6110 | 2 | Closed | 2019-08-20 | 2023-03-01",
                // A wellbore with nothing perforated is still a wellbore.
                "Arroyo State # 2 | Wellbore 1 |  |  |  |  |  |  |  |  | "
            });
            today.FiltersText.ShouldStartWith("As of ");

            // Before the lower set was closed it was open; before anything was shot there is nothing to list.
            Column(await RunAsync("wellbore-and-perforations", x => x.To = new DateOnly(2022, 1, 1)), "status").Take(2).ShouldBe(new object?[] { "Open", "Open" });
            Column(await RunAsync("wellbore-and-perforations", x => x.To = new DateOnly(2019, 8, 1)), "top").ShouldBe(new object?[] { null, null });
        });
    }

    [Fact]
    public async Task Casing_lists_the_casing_and_liners_in_the_hole_with_their_components_and_depths()
    {
        var tenant = await NewTenantAsync("rd-casing");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            await SeedDownholeAsync(well, completion);

            Lines(await RunAsync("casing")).ShouldBe(new[]
            {
                "Arroyo State # 1 | Wellbore 1 | Surface casing | 2019-08-01 | 28 | Casing | 8.625 | 24 | J-55 | 1150 | 0 | 1150",
                "Arroyo State # 1 | Wellbore 1 | Production casing | 2019-08-08 | 150 | Casing | 5.5 | 17 | J-55 | 6228.5 | 0 | 6228.5",
                "Arroyo State # 1 | Wellbore 1 | Production casing | 2019-08-08 | 1 | Float shoe | 5.5 |  |  | 1.5 | 6228.5 | 6230.0",
                // A string run but not yet described is listed, so it is not forgotten.
                "Arroyo State # 1 | Wellbore 1 | Production liner | 2024-07-01 |  |  |  |  |  |  | 6000 | "
            });

            // The liner was not in the hole before it was run.
            (await RunAsync("casing", x => x.To = Before)).RowCount.ShouldBe(3);
            (await RunAsync("casing", x => x.To = new DateOnly(2019, 8, 5))).RowCount.ShouldBe(1);
        });
    }

    [Fact]
    public async Task Rods_and_tubing_lists_what_is_in_the_hole_on_a_date_or_what_was_run_in_a_range()
    {
        var tenant = await NewTenantAsync("rd-rods");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            await SeedDownholeAsync(well, completion);

            var now = await RunAsync("rods-and-tubing");
            Lines(now).ShouldBe(new[]
            {
                "Arroyo State # 1 | Wellbore 1 | Tubing | Tubing | 2024-06-02 |  | 186 | Tubing | 2.875 | 6.5 | J-55 | 5840.4 | 14 | 5854.4",
                "Arroyo State # 1 | Wellbore 1 | Tubing | Tubing | 2024-06-02 |  | 1 | Packer | 5.5 |  |  | 7.2 | 5854.4 | 5861.6",
                "Arroyo State # 1 | Wellbore 1 | Rods | Rods | 2024-06-03 |  | 237 | Rods | 0.875 |  |  | 5925 | 0 | 5925"
            });
            now.Dates.ShouldBe(ReportDates.AsOf);

            // The string pulled on June 1 was in the hole in May and is gone today.
            var then = await RunAsync("rods-and-tubing", x => x.To = Before);
            Lines(then).ShouldBe(new[] { "Arroyo State # 1 | Wellbore 1 | Tubing | Tubing | 2019-08-12 | 2024-06-01 | 180 | Tubing | 2.875 | 6.5 | J-55 | 5650 | 14 | 5664" });

            // Run in a range: by run date, whether pulled since or not.
            var run = await RunAsync("rods-and-tubing", x => { x.Option = "run-in-range"; x.From = new DateOnly(2019, 8, 1); x.To = new DateOnly(2019, 12, 31); });
            run.Dates.ShouldBe(ReportDates.Range);
            Column(run, "run").ShouldBe(new object?[] { new DateOnly(2019, 8, 12) });
            Column(run, "pulled").ShouldBe(new object?[] { new DateOnly(2024, 6, 1) });
            run.FiltersText.ShouldBe("Aug 1 to Dec 31, 2019 · Run within the dates");
            Column(await RunAsync("rods-and-tubing", x => { x.Option = "run-in-range"; x.From = new DateOnly(2024, 6, 2); x.To = new DateOnly(2024, 6, 2); }), "run")
                .Distinct().ShouldBe(new object?[] { new DateOnly(2024, 6, 2) });

            await Should.ThrowAsync<BusinessException>(() => RunAsync("rods-and-tubing", x => x.Option = "sideways"));
        });
    }

    [Fact]
    public async Task String_tally_lists_one_string_in_order_with_running_length_and_depths()
    {
        var tenant = await NewTenantAsync("rd-tally");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var d = await SeedDownholeAsync(well, completion);
            var (other, otherCompletion) = await AddWellAsync(b, "2", On(b, b.Active, place: 2), leaseId: b.Lease2Id);
            var elsewhere = await SeedDownholeAsync(other, otherCompletion);

            var result = await RunAsync("string-tally", x => { x.WellId = well.Id; x.RecordId = d.Tubing; });
            Lines(result).ShouldBe(new[] { "1 | 186 | Tubing | 2.875 | 6.5 | J-55 | 5840.4 | 5840.4 | 14 | 5854.4", "2 | 1 | Packer | 5.5 |  |  | 7.2 | 5847.6 | 5854.4 | 5861.6" });
            result.Totals![result.Info.Columns.FindIndex(x => x.Key == "length")].ShouldBe(5847.6m);
            result.FiltersText.ShouldBe("Arroyo State # 1 · Tubing run Jun 2, 2024");

            // A string run with nothing in it yet has nothing to tally.
            (await RunAsync("string-tally", x => { x.WellId = well.Id; x.RecordId = d.EmptyString; })).RowCount.ShouldBe(0);

            (await Should.ThrowAsync<BusinessException>(() => RunAsync("string-tally"))).Code.ShouldBe(ReportRunner.WellRequired);
            (await Should.ThrowAsync<BusinessException>(() => RunAsync("string-tally", x => x.WellId = well.Id))).Code.ShouldBe(ReportRunner.RecordRequired);
            // Another well's string is not this well's; and a well outside one's access is not there.
            await Should.ThrowAsync<EntityNotFoundException>(() => RunAsync("string-tally", x => { x.WellId = well.Id; x.RecordId = elsewhere.Tubing; }));
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));
            await AsUserAsync(user, async () =>
            {
                (await RunAsync("string-tally", x => { x.WellId = well.Id; x.RecordId = d.Tubing; })).RowCount.ShouldBe(2);
                await Should.ThrowAsync<EntityNotFoundException>(() => RunAsync("string-tally", x => { x.WellId = other.Id; x.RecordId = elsewhere.Tubing; }));
            });
        });
    }

    [Fact]
    public async Task Cement_lists_each_job_with_its_interval_sacks_and_how_the_top_was_found()
    {
        var tenant = await NewTenantAsync("rd-cement");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            await SeedDownholeAsync(well, completion);
            await Detail.AddCementJobAsync(well.Id, new SaveCementJobDto { WellboreId = well.Wellbores.Single().Id, Top = 5800, Bottom = 6000 });

            Lines(await RunAsync("cement")).ShouldBe(new[]
            {
                "Arroyo State # 1 | Wellbore 1 | Surface casing | 0 | 1150 | 450 | Lead 300 sx C; Tail 150 sx C | Circulated | 2019-08-02 | Returns to surface.",
                "Arroyo State # 1 | Wellbore 1 |  | 5800 | 6000 |  |  |  |  | "
            });
        });
    }

    [Fact]
    public async Task Pre_pull_is_one_sheet_of_what_is_in_the_well_on_the_date()
    {
        var tenant = await NewTenantAsync("rd-prepull");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            await SeedDownholeAsync(well, completion);

            var result = await RunAsync("pre-pull", x => x.WellId = well.Id);

            var sheet = result.Sheet.ShouldNotBeNull();
            sheet.Heading.ShouldBe("Arroyo State # 1");
            sheet.Facts.Select(x => $"{x.Label}: {x.Value}").ShouldBe(new[]
            {
                "Total depth: 6,240 ft", "Plug-back depth: 6,180 ft", "Kelly bushing above ground: 14 ft", "Status: Active", "Lift type: Rod pump",
                "Battery: Arroyo Central", "Route: Route A", "Foreman: Dana Ortiz"
            });
            sheet.Sections.Select(x => x.Title).ShouldBe(new[]
            {
                "Surface casing · run Aug 1, 2019", "Production casing · run Aug 8, 2019", "Production liner · run Jul 1, 2024", "Tubing · run Jun 2, 2024",
                "Rods · run Jun 3, 2024", "Open perforations", "Plugs and junk", "Last fluid level"
            });
            // The sections are the report's groups, in the same order, so the workbook and the screen say the same.
            result.Groups.Select(x => x.Heading).ShouldBe(sheet.Sections.Where(x => x.Title != "Production liner · run Jul 1, 2024").Select(x => x.Title));
            sheet.Sections.Single(x => x.Title.StartsWith("Production liner")).EmptyText.ShouldBe("Nothing entered for this string yet. It starts at 6,000 ft.");

            var lines = Lines(result);
            lines.ShouldContain("Tubing · run Jun 2, 2024 | Packer | 1 | 5.5 |  |  | 7.2 | 5854.4 | 5861.6 |  | ");
            lines.ShouldContain("Open perforations | Completion 1 |  |  |  |  |  | 5990 | 6040 | 2019-08-20 | 4 shots per foot");
            lines.ShouldContain("Plugs and junk | Cast iron bridge plug |  |  |  |  |  | 6060 |  | 2023-03-01 | Isolates lower set.");
            lines.Count(x => x.StartsWith("Open perforations")).ShouldBe(1);
            lines.Single(x => x.StartsWith("Last fluid level")).ShouldStartWith("Last fluid level | Producing |  |  |  |  |  | 4180 |  | ");

            // In May 2024 the first tubing string was still in the hole, and there were no rods.
            var before = await RunAsync("pre-pull", x => { x.WellId = well.Id; x.To = Before; });
            before.Sheet!.Subheading.ShouldBe("As of May 1, 2024");
            before.Sheet.Sections.Select(x => x.Title).ShouldContain("Tubing · run Aug 12, 2019");
            before.Sheet.Sections.Single(x => x.Title == "Rods").EmptyText.ShouldBe("None in the hole.");
            before.Sheet.Sections.Single(x => x.Title == "Last fluid level").EmptyText.ShouldBe("None recorded.");
            before.Sheet.Sections.Select(x => x.Title).ShouldNotContain("Production liner · run Jul 1, 2024");
        });
    }

    [Fact]
    public async Task Pre_pull_of_a_well_with_nothing_recorded_says_so_section_by_section()
    {
        var tenant = await NewTenantAsync("rd-prepull-empty");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, _) = await AddWellAsync(b, "1");

            var result = await RunAsync("pre-pull", x => x.WellId = well.Id);
            result.RowCount.ShouldBe(0);
            result.Sheet!.Sections.Select(x => $"{x.Title}: {x.EmptyText}").ShouldBe(new[]
            {
                "Casing: None in the hole.", "Tubing: None in the hole.", "Rods: None in the hole.", "Open perforations: None.", "Plugs and junk: None in the hole.",
                "Last fluid level: None recorded."
            });

            var user = Guid.NewGuid();
            await LimitAsync(user);
            await AsUserAsync(user, () => Should.ThrowAsync<EntityNotFoundException>(() => RunAsync("pre-pull", x => x.WellId = well.Id)));
        });
    }
}
