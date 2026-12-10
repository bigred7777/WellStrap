using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Drilling;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Tenancy.Drilling;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports;

public class DrillingReportsTests : DrillingTestBase
{
    private static readonly string[] Keys = { "drilling-days", "drilling-time-by-operation", "bit-record" };

    private static Action<RunReportDto> In(int from, int to, string? option = null) => x =>
    {
        x.From = March(from);
        x.To = March(to);
        x.Option = option;
    };

    /// <summary>Three days with depths, a log on two of them, and two bits with runs.</summary>
    private async Task<Rig> SeedDrilledAsync()
    {
        var r = await SeedJobAsync();
        var depths = new decimal[] { 420, 1850, 3460 };
        for (var i = 0; i < 3; i++)
        {
            await Drilling.UpdateDayAsync(r.EventId, r.Days[i], new SaveDrillingDayDto
            {
                StartTime = new TimeOnly(6, 0), Depth = depths[i], TrueVerticalDepth = depths[i] - 1, MudWeight = 8.6m + i * 0.2m, Viscosity = 34 + i,
                PresentOperations = $"Day {i + 1}"
            });
        }

        await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("12:00", "Rig up and rig down"));
        await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("18:00", "Drilling"));
        await Drilling.AddLineAsync(r.EventId, r.Days[1], await LineAsync("21:00", "Drilling"));
        await Drilling.AddLineAsync(r.EventId, r.Days[1], await LineAsync("06:00", "Tripping"));

        var one = (await Drilling.AddBitAsync(r.EventId, Bit(1, 0, 1850, 12.25m))).Bits.Single().Id;
        var two = (await Drilling.AddBitAsync(r.EventId, Bit(2, 1850, null))).Bits.Single(x => x.Number == 2).Id;
        await Drilling.AddRunAsync(r.EventId, r.Days[0], new SaveBitRunDto { BitId = one, Hours = 6, Feet = 420, WeightOnBit = 18, RotaryRpm = 90 });
        await Drilling.AddRunAsync(r.EventId, r.Days[1], new SaveBitRunDto { BitId = one, Hours = 15, Feet = 1430, WeightOnBit = 20, RotaryRpm = 100 });
        await Drilling.AddRunAsync(r.EventId, r.Days[2], new SaveBitRunDto { BitId = two, Hours = 20, Feet = 1610 });
        return r;
    }

    [Fact]
    public async Task Drilling_days_lists_each_day_as_the_job_page_does_and_counts_days_before_the_range()
    {
        var tenant = await NewTenantAsync("drl-rep-days");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedDrilledAsync();
            var result = await RunAsync("drilling-days", In(1, 31));
            result.Info.Columns.Select(x => x.Label).ShouldBe(new[]
            {
                "Well", "Job", "Day", "Date", "From spud", "Depth", "TVD", "Made", "Hours", "Mud wt", "Viscosity", "Present operations"
            });
            Lines(result).ShouldBe(new[]
            {
                "Arroyo State | 9 | Drill new well | 1 | 2026-03-02 | 0 | 420 | 419 | 420 | 12 | 8.6 | 34 | Day 1",
                "Arroyo State | 9 | Drill new well | 2 | 2026-03-03 | 1 | 1850 | 1849 | 1430 | 24 | 8.8 | 35 | Day 2",
                "Arroyo State | 9 | Drill new well | 3 | 2026-03-04 | 2 | 3460 | 3459 | 1610 |  | 9 | 36 | Day 3"
            });

            // The same figures as the job's own page.
            var page = await Drilling.GetAsync(r.EventId);
            result.Groups.Single().Rows.Select(x => (x.Cells[2], x.Cells[5], x.Cells[7])).ShouldBe(page.Days.Select(x => ((object?)x.Number, (object?)x.Depth, (object?)x.Made)));

            // A day outside the range is not listed, and still counts for the days after it.
            Lines(await RunAsync("drilling-days", In(4, 4))).ShouldBe(new[] { "Arroyo State | 9 | Drill new well | 3 | 2026-03-04 | 2 | 3460 | 3459 | 1610 |  | 9 | 36 | Day 3" });
            Lines(await RunAsync("drilling-days", In(5, 31))).ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Drilling_time_is_by_operation_with_each_ones_share_of_the_jobs_logged_hours()
    {
        var tenant = await NewTenantAsync("drl-rep-time");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedDrilledAsync();
            var result = await RunAsync("drilling-time-by-operation", In(1, 31));
            Lines(result).ShouldBe(new[]
            {
                "Arroyo State # 9 · Drill new well | Drilling | 21 | 58.3",
                "Arroyo State # 9 · Drill new well | Tripping | 9 | 25",
                "Arroyo State # 9 · Drill new well | Rig up and rig down | 6 | 16.7"
            });
            // Hours add up; a share of a job is not added to a share of another.
            result.Totals!.Select(Text).ShouldBe(new[] { "", "36", "" });

            // Only lines of days in the range, as shares of those days' hours.
            Lines(await RunAsync("drilling-time-by-operation", In(2, 2))).ShouldBe(new[]
            {
                "Arroyo State # 9 · Drill new well | Drilling | 6 | 50", "Arroyo State # 9 · Drill new well | Rig up and rig down | 6 | 50"
            });

            // A second job, and one line an operation across both.
            var other = (await AddWellAsync(r.B, "10")).well;
            var second = await DrillingEventAsync(other, 10);
            var day = (await EventService.GetAsync(second)).Days.Single().Id;
            await Drilling.AddLineAsync(second, day, await LineAsync("18:00", "Drilling"));
            Lines(await RunAsync("drilling-time-by-operation", In(1, 31, "all"))).ShouldBe(new[] { "Drilling | 33 | 68.8", "Tripping | 9 | 18.8", "Rig up and rig down | 6 | 12.5" });
            (await RunAsync("drilling-time-by-operation", In(1, 31))).Groups.Select(x => x.Heading).ShouldBe(new[] { "Arroyo State # 9 · Drill new well", "Arroyo State # 10 · Drill new well" });
        });
    }

    [Fact]
    public async Task The_bit_record_sums_each_bits_runs_and_averages_what_was_entered()
    {
        var tenant = await NewTenantAsync("drl-rep-bits");
        await InTenantAsync(tenant, async () =>
        {
            await SeedDrilledAsync();
            var result = await RunAsync("bit-record", In(1, 31));
            result.Info.Columns.Select(x => x.Label).ShouldBe(new[]
            {
                "Well", "Job", "No.", "Size, in", "Make", "Type", "Serial number", "In", "Out", "Feet", "Hours", "ft/h", "WOB, klb", "Rotary RPM"
            });
            Lines(result).ShouldBe(new[]
            {
                "Arroyo State | 9 | Drill new well | 1 | 12.25 | Caprock Bits | PDC | SN-1 | 0 | 1850 | 1850 | 21 | 88.1 | 19 | 95",
                "Arroyo State | 9 | Drill new well | 2 | 7.875 | Caprock Bits | PDC | SN-2 | 1850 |  | 1610 | 20 | 80.5 |  | "
            });

            // A bit is listed when its job has a day in the range, with the whole of what it did.
            Lines(await RunAsync("bit-record", In(4, 4))).Count.ShouldBe(2);
            Lines(await RunAsync("bit-record", In(5, 31))).ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task A_limited_user_sees_only_their_wells_jobs_in_every_drilling_report()
    {
        var tenant = await NewTenantAsync("drl-rep-limit");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedDrilledAsync();
            var far = (await AddWellAsync(r.B, "1", On(r.B, r.B.Active, place: 2), leaseId: r.B.Lease2Id)).well;
            var theirs = await DrillingEventAsync(far, 2);
            var day = (await EventService.GetAsync(theirs)).Days.Single().Id;
            await Drilling.UpdateDayAsync(theirs, day, new SaveDrillingDayDto { StartTime = new TimeOnly(6, 0), Depth = 900 });
            await Drilling.AddLineAsync(theirs, day, await LineAsync("18:00", "Fishing"));
            var bit = (await Drilling.AddBitAsync(theirs, Bit(7))).Bits.Single().Id;
            await Drilling.AddRunAsync(theirs, day, new SaveBitRunDto { BitId = bit, Hours = 12, Feet = 900 });

            // Unlimited, the far job is in all three, and across jobs its hours are counted.
            foreach (var key in Keys)
            {
                Lines(await RunAsync(key, In(1, 31))).ShouldContain(x => x.Contains("Bluff Unit"), key);
            }

            Lines(await RunAsync("drilling-time-by-operation", In(1, 31, "all"))).ShouldContain("Fishing | 12 | 25");

            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, r.B.RouteId));
            await AsUserAsync(user, async () =>
            {
                foreach (var key in Keys)
                {
                    var lines = Lines(await RunAsync(key, In(1, 31)));
                    lines.ShouldNotBeEmpty(key);
                    lines.ShouldNotContain(x => x.Contains("Bluff Unit") || x.Contains("Fishing"), key);
                }

                Lines(await RunAsync("drilling-time-by-operation", In(1, 31, "all"))).ShouldBe(new[] { "Drilling | 21 | 58.3", "Tripping | 9 | 25", "Rig up and rig down | 6 | 16.7" });
            });
        });
    }

    [Fact]
    public async Task The_well_events_report_calls_a_drilling_job_drilling()
    {
        var tenant = await NewTenantAsync("drl-rep-events");
        await InTenantAsync(tenant, async () =>
        {
            await SeedJobAsync();
            var result = await RunAsync("well-events", x =>
            {
                x.From = Today.AddDays(-30);
                x.To = Today;
            });
            var category = result.Info.Columns.ToList().FindIndex(x => x.Label == "Category");
            result.Groups.SelectMany(x => x.Rows).Single().Cells[category].ShouldBe("Drilling");
        });
    }

    [Fact]
    public void No_drilling_report_has_a_money_column_and_they_are_a_group_of_three()
    {
        var reports = GetRequiredService<System.Collections.Generic.IEnumerable<Report>>().Where(x => x.Group == ReportGroup.Drilling).ToList();
        reports.Select(x => x.Key).OrderBy(x => x).ShouldBe(Keys.OrderBy(x => x));
        reports.SelectMany(x => x.Columns).Select(x => x.Label).ShouldNotContain(x => x.Contains("Cost") || x.Contains("Amount") || x.Contains("$") || x.Contains("AFE"));
        reports.ShouldAllBe(x => x.DataPermission == WellheadDynamics.WellStrap.Permissions.WellStrapPermissions.Wells.Default);
    }
}
