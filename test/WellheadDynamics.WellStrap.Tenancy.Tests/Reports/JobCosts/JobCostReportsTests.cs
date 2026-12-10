using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Authorization;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports.JobCosts;

public class JobCostReportsTests : ReportTestBase
{
    private static readonly DateOnly D1 = new(2025, 3, 1);
    private static DateOnly Day(int n) => D1.AddDays(n - 1);
    private static int Col(ReportResultDto result, string key) => result.Info.Columns.FindIndex(x => x.Key == key);
    private static void March(RunReportDto x) => (x.From, x.To) = (Day(1), Day(31));
    private WellEventManager Events => GetRequiredService<WellEventManager>();
    private JobCostManager Costs => GetRequiredService<JobCostManager>();
    private static readonly string[] Keys = { "job-cost-summary", "costs-by-expense-item", "daily-job-costs" };

    /// <summary>A job on a well: its event, filed under the day work started, and each day's lines.</summary>
    private async Task<WellEvent> JobAsync(Well well, string summary, int started, ExpenseClass? expenseClass, string? afe, decimal? amount, params (int Day, (string Item, decimal Amount)[] Lines)[] days)
    {
        var items = (await GetRequiredService<IJobCostListsAppService>().GetExpenseItemsAsync(true)).Items.ToDictionary(x => x.Name, x => x.Id);
        var e = await Events.CreateAsync(well, new WellEventValues(WellEventCategory.Subsurface, summary, WorkStarted: Day(started), ExpenseClass: expenseClass));
        await Costs.SetAfeAsync(e, afe, amount);
        foreach (var (day, lines) in days)
        {
            var logged = await Events.SetDayAsync(e, null, Day(day), 8, null);
            foreach (var (item, cost) in lines)
            {
                await Costs.AddAsync(e, logged.Id, new CostValues(items[item], cost));
            }
        }

        return e;
    }

    /// <summary>
    /// The mockup's pump change (13,620.00 against W-2611 for 28,000.00), a tubing leak under the same AFE typed
    /// in lower case with no amount, a rod part with no AFE, a job with an AFE and no costs yet, and an event with
    /// neither; and on the second lease a stuck pump with a day's cost in March and another in April.
    /// </summary>
    private async Task<Basics> SeedJobsAsync()
    {
        var b = await SeedBasicsAsync();
        var one = (await AddWellAsync(b, "1")).well;
        var two = (await AddWellAsync(b, "2")).well;
        var far = (await AddWellAsync(b, "1", On(b, b.Active, place: 2), leaseId: b.Lease2Id)).well;
        await JobAsync(one, "Pump change", 2, ExpenseClass.Workover, "W-2611", 28000m,
            (2, new[] { ("Rig time", 3325m), ("Downhole pump", 6480m), ("Rods", 1140m), ("Trucking", 650m), ("Supervision", 800m) }),
            (3, new[] { ("Rig time", 1050m), ("Chemicals", 975m), ("Supervision", 400m), ("Downhole pump", -1200m) }));
        await JobAsync(two, "Tubing leak", 11, ExpenseClass.Workover, "w-2611", null, (11, new[] { ("Tubing", 8320m) }));
        await JobAsync(one, "Rod part", 24, ExpenseClass.LeaseOperating, null, null, (24, new[] { ("Rods", 4180.5m) }));
        await JobAsync(two, "Planned frac", 20, ExpenseClass.Capital, "C-0418", 65000m);
        await JobAsync(two, "Painted the unit", 5, null, null, null, (5, Array.Empty<(string, decimal)>()));
        await JobAsync(far, "Stuck pump", 9, null, null, null, (9, new[] { ("Rig time", 6905m) }), (35, new[] { ("Rig time", 100m) }));
        return b;
    }

    [Fact]
    public async Task The_summary_lists_each_job_with_costs_or_an_afe_and_never_adds_afe_amounts()
    {
        var tenant = await NewTenantAsync("rjc-summary");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedJobsAsync();
            var result = await RunAsync("job-cost-summary", March);
            (result.Info.GroupLabel, result.Info.Group).ShouldBe(("Lease", ReportGroup.JobCosts));
            Lines(result).ShouldBe(new[]
            {
                "Arroyo State | 2025-03-02 | 1 | Pump change | Workover | W-2611 | 28000 | 13620 | 14380 | 2",
                "Arroyo State | 2025-03-11 | 2 | Tubing leak | Workover | w-2611 |  | 8320 |  | 1",
                "Arroyo State | 2025-03-20 | 2 | Planned frac | Capital | C-0418 | 65000 | 0 | 65000 | 0",
                "Arroyo State | 2025-03-24 | 1 | Rod part | LOE |  |  | 4180.5 |  | 1",
                // An event is listed with the whole of its costs, whenever the work was done.
                "Bluff Unit | 2025-03-09 | 1 | Stuck pump |  |  |  | 7005 |  | 2"
            });
            result.Totals![Col(result, "spent")].ShouldBe(33125.5m);
            result.Groups[0].Subtotals![Col(result, "spent")].ShouldBe(26120.5m);
            // The same AFE on two events is one budget: amounts and what remains are never added up.
            foreach (var key in new[] { "afeAmount", "remaining", "daysWorked" })
            {
                result.Totals[Col(result, key)].ShouldBeNull();
                result.Groups[0].Subtotals![Col(result, key)].ShouldBeNull();
            }

            // By the event's own date.
            Lines(await RunAsync("job-cost-summary", x => (x.From, x.To) = (Day(9), Day(11)))).Select(x => x.Split(" | ")[3]).ShouldBe(new[] { "Tubing leak", "Stuck pump" });
            (await RunAsync("job-cost-summary", x => (x.From, x.To) = (Day(32), Day(60)))).RowCount.ShouldBe(0);
            Lines(await RunAsync("job-cost-summary", x => { March(x); x.LeaseId = b.Lease2Id; })).Count.ShouldBe(1);
        });
    }

    [Fact]
    public async Task Costs_by_expense_item_add_up_the_lines_worked_in_the_range()
    {
        var tenant = await NewTenantAsync("rjc-items");
        await InTenantAsync(tenant, async () =>
        {
            await SeedJobsAsync();
            var result = await RunAsync("costs-by-expense-item", March);
            result.Info.GroupLabel.ShouldBeNull();
            Lines(result).ShouldBe(new[]
            {
                "Rig time | 8310 | 3 | 11280", "Tubing | 8324 | 1 | 8320", "Rods | 8322 | 2 | 5320.5", "Downhole pump | 8320 | 2 | 5280",
                "Supervision | 8390 | 2 | 1200", "Chemicals | 8340 | 1 | 975", "Trucking | 8350 | 1 | 650"
            });
            // The April day of the stuck pump is not in March.
            result.Totals![Col(result, "amount")].ShouldBe(33025.5m);
            result.Totals[Col(result, "lines")].ShouldBe(12);
            Lines(await RunAsync("costs-by-expense-item", x => (x.From, x.To) = (Day(32), Day(61)))).ShouldBe(new[] { "Rig time | 8310 | 1 | 100" });

            result = await RunAsync("costs-by-expense-item", x => { March(x); x.Option = "lease"; });
            result.Info.GroupLabel.ShouldBe("Lease");
            Lines(result).ShouldBe(new[]
            {
                "Arroyo State | Tubing | 8324 | 1 | 8320", "Arroyo State | Rods | 8322 | 2 | 5320.5", "Arroyo State | Downhole pump | 8320 | 2 | 5280",
                "Arroyo State | Rig time | 8310 | 2 | 4375", "Arroyo State | Supervision | 8390 | 2 | 1200", "Arroyo State | Chemicals | 8340 | 1 | 975",
                "Arroyo State | Trucking | 8350 | 1 | 650", "Bluff Unit | Rig time | 8310 | 1 | 6905"
            });
            result.Groups[0].Subtotals![Col(result, "amount")].ShouldBe(26120.5m);
            result.Totals![Col(result, "amount")].ShouldBe(33025.5m);

            result = await RunAsync("costs-by-expense-item", x => { March(x); x.Option = "class"; });
            result.Info.GroupLabel.ShouldBe("Expense class");
            result.Groups.Select(x => (x.Heading, x.Subtotals![Col(result, "amount")])).ShouldBe(new (string?, object?)[]
            {
                ("Lease operating expense", 4180.5m), ("Workover", 21940m), ("No class", 6905m)
            });
            result.Totals![Col(result, "amount")].ShouldBe(33025.5m);
        });
    }

    [Fact]
    public async Task Daily_job_costs_give_each_days_cost_and_the_jobs_running_total()
    {
        var tenant = await NewTenantAsync("rjc-daily");
        await InTenantAsync(tenant, async () =>
        {
            await SeedJobsAsync();
            var result = await RunAsync("daily-job-costs", March);
            Lines(result).ShouldBe(new[]
            {
                "Arroyo State | 2025-03-02 | 1 | Pump change | 12395 | 12395", "Arroyo State | 2025-03-03 | 1 | Pump change | 1225 | 13620",
                "Arroyo State | 2025-03-24 | 1 | Rod part | 4180.5 | 4180.5", "Arroyo State | 2025-03-11 | 2 | Tubing leak | 8320 | 8320",
                "Bluff Unit | 2025-03-09 | 1 | Stuck pump | 6905 | 6905"
            });
            result.Totals![Col(result, "cost")].ShouldBe(33025.5m);
            result.Totals[Col(result, "running")].ShouldBeNull();

            // The running total is the job's, counting what was spent before the range.
            Lines(await RunAsync("daily-job-costs", x => (x.From, x.To) = (Day(3), Day(40)))).ShouldBe(new[]
            {
                "Arroyo State | 2025-03-03 | 1 | Pump change | 1225 | 13620", "Arroyo State | 2025-03-24 | 1 | Rod part | 4180.5 | 4180.5",
                "Arroyo State | 2025-03-11 | 2 | Tubing leak | 8320 | 8320", "Bluff Unit | 2025-03-09 | 1 | Stuck pump | 6905 | 6905",
                "Bluff Unit | 2025-04-04 | 1 | Stuck pump | 100 | 7005"
            });
        });
    }

    [Fact]
    public async Task Without_job_costs_the_reports_are_neither_listed_nor_run()
    {
        var tenant = await NewTenantAsync("rjc-perm");
        await InTenantAsync(tenant, async () =>
        {
            await SeedJobsAsync();
            (await Reports.GetListAsync()).Where(x => x.Group == ReportGroup.JobCosts).Select(x => x.Key).ShouldBe(Keys, ignoreOrder: true);
            using (Permissions.Deny(WellStrapPermissions.JobCosts.Default, WellStrapPermissions.JobCosts.Edit))
            {
                (await Reports.GetListAsync()).ShouldNotContain(x => x.Group == ReportGroup.JobCosts);
                foreach (var key in Keys)
                {
                    await Should.ThrowAsync<AbpAuthorizationException>(() => RunAsync(key, March));
                }
            }
        });
    }

    [Fact]
    public async Task Costs_by_expense_item_add_up_only_what_the_user_can_see()
    {
        var tenant = await NewTenantAsync("rjc-limited");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedJobsAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));
            await AsUserAsync(user, async () =>
            {
                foreach (var option in new[] { "none", "lease", "class" })
                {
                    var result = await RunAsync("costs-by-expense-item", x => { March(x); x.Option = option; });
                    result.Totals![Col(result, "amount")].ShouldBe(26120.5m);
                    result.Groups.ShouldNotContain(x => x.Heading == "Bluff Unit" || x.Heading == "No class");
                }

                Lines(await RunAsync("costs-by-expense-item", March)).ShouldContain("Rig time | 8310 | 2 | 4375");
                var summary = await RunAsync("job-cost-summary", March);
                summary.Totals![Col(summary, "spent")].ShouldBe(26120.5m);
                var daily = await RunAsync("daily-job-costs", March);
                daily.Totals![Col(daily, "cost")].ShouldBe(26120.5m);
            });

            var nobody = Guid.NewGuid();
            await LimitAsync(nobody);
            await AsUserAsync(nobody, async () =>
            {
                foreach (var key in Keys)
                {
                    (await RunAsync(key, March)).RowCount.ShouldBe(0);
                }
            });
        });
    }
}
