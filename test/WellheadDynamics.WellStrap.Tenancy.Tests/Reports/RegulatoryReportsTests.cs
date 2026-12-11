using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Authorization;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Regulatory;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Tenancy.Regulatory;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports;

public class RegulatoryReportsTests : RegulatoryTestBase
{
    private static readonly string[] Keys = { "regulatory-oil", "regulatory-gas", "regulatory-dispositions" };
    private static string MonthName => D(1).ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);

    private Task<ReportResultDto> OfMonthAsync(string key, Guid? operatorId = null) =>
        RunAsync(key, x => { x.From = D(1); x.To = D(5); x.OperatorId = operatorId; });

    /// <summary>The second battery has a day nobody is allocated, and the "Sale" disposition loses its code.</summary>
    private async Task<Reg> SeedMixedAsync()
    {
        var s = await SeedRegAsync();
        await OwnIdsAsync(s);
        await DirectOnAsync(s.B.Battery2Id, D(2), 9, 0, 4);
        var sale = (await Lists.GetItemsAsync(WellheadDynamics.WellStrap.Lists.ListKind.RunTicketDisposition)).Items.Single(x => x.Id == s.Sale);
        await Lists.UpdateItemAsync(sale.Id, new WellheadDynamics.WellStrap.Lists.SaveListItemDto { Kind = sale.Kind, Name = sale.Name, SortOrder = sale.SortOrder });
        return s;
    }

    [Fact]
    public async Task The_oil_and_gas_statements_are_the_months_lines()
    {
        var tenant = await NewTenantAsync("reg-reports");
        await InTenantAsync(tenant, async () =>
        {
            await SeedMixedAsync();
            var month = await MonthAsync();
            month.Lines.Count.ShouldBe(3);

            var oil = await OfMonthAsync("regulatory-oil");
            Lines(oil).ShouldBe(month.Lines.Select(x => string.Join(" | ", new[]
            {
                MonthName, x.District ?? "", x.Kind == LineKind.NotAllocated ? "Not allocated" : x.RegulatoryId!, x.Label, x.ClassName ?? "", x.BatteryName, x.ComminglePermit ?? "",
                Text(x.OilOpening), Text(x.OilProduction), Text(x.OilDispositions), Text(x.OilNoCode), Text(x.OilClosing)
            })));
            Lines(oil).ShouldBe(new[]
            {
                $"{MonthName} | 08 | C-2 | Arroyo State # 2 | Oil | Arroyo Central |  | 50 | 63 | 13 | 30 | 70",
                $"{MonthName} | 08 | W-1 | Arroyo State # 1 | Oil | Arroyo Central |  | 150 | 188 | 38 | 90 | 210",
                $"{MonthName} |  | Not allocated | Not allocated |  | Bluff North |  | 0 | 9 | 9 | 0 | 0"
            });
            // Stock is a level, not a flow: it is not added up down the page.
            oil.Totals!.Select(Text).ShouldBe(new[] { "", "", "", "", "", "", "", "260", "60", "120", "" });

            var gas = await OfMonthAsync("regulatory-gas");
            Lines(gas).ShouldBe(new[]
            {
                $"{MonthName} | 08 | C-2 | Arroyo State # 2 | Oil | Arroyo Central | 130 | 130 | 0",
                $"{MonthName} | 08 | W-1 | Arroyo State # 1 | Oil | Arroyo Central | 390 | 390 | 0",
                $"{MonthName} |  | Not allocated | Not allocated |  | Bluff North | 4 | 4 | 0"
            });
        });
    }

    [Fact]
    public async Task Dispositions_by_code_has_a_line_for_each_code_a_line_used_and_one_for_no_code()
    {
        var tenant = await NewTenantAsync("reg-reports-codes");
        await InTenantAsync(tenant, async () =>
        {
            await SeedMixedAsync();
            Lines(await OfMonthAsync("regulatory-dispositions")).ShouldBe(new[]
            {
                $"{MonthName} | C-2 | Arroyo Central | Oil | 0 | Pipeline | 13 | 0 | 0 | 13",
                $"{MonthName} | C-2 | Arroyo Central | Oil |  | No code | 0 | 30 | 0 | 30",
                $"{MonthName} | C-2 | Arroyo Central | Gas | 2 | Transmission line | 125 | 0 | 0 | 125",
                $"{MonthName} | C-2 | Arroyo Central | Gas | 3 | Processing plant | 0 | 0 | 5 | 5",
                $"{MonthName} | W-1 | Arroyo Central | Oil | 0 | Pipeline | 38 | 0 | 0 | 38",
                $"{MonthName} | W-1 | Arroyo Central | Oil |  | No code | 0 | 90 | 0 | 90",
                $"{MonthName} | W-1 | Arroyo Central | Gas | 2 | Transmission line | 375 | 0 | 0 | 375",
                $"{MonthName} | W-1 | Arroyo Central | Gas | 3 | Processing plant | 0 | 0 | 15 | 15",
                $"{MonthName} | Not allocated | Bluff North | Oil | 1 | Truck | 0 | 0 | 9 | 9",
                $"{MonthName} | Not allocated | Bluff North | Gas | 3 | Processing plant | 0 | 0 | 4 | 4"
            });
        });
    }

    [Fact]
    public async Task The_notes_carry_what_is_not_ready_and_a_range_of_months_is_a_statement_for_each()
    {
        var tenant = await NewTenantAsync("reg-reports-notes");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedMixedAsync();
            await CloseAsync(s.B.BatteryId, Ago(D(3)));
            var days = DateTime.DaysInMonth(D(1).Year, D(1).Month);

            var oil = await OfMonthAsync("regulatory-oil");
            oil.Notes.ShouldBe(new[]
            {
                $"{MonthName}: days not closed: Arroyo Central ({days - 3}), Bluff North ({days}).",
                $"{MonthName}: oil with no code: Arroyo Central, Sale, 120 bbl.",
                $"{MonthName}: battery days not allocated: Bluff North (1)."
            });
            (await OfMonthAsync("regulatory-gas")).Notes.ShouldBe(oil.Notes);
            (await OfMonthAsync("regulatory-dispositions")).Notes.ShouldBe(oil.Notes);

            // Two months asked for: a statement for each, under its own heading.
            await DirectOnAsync(s.B.Battery2Id, D(1).AddMonths(-1), 3, 0, 0);
            var two = await RunAsync("regulatory-oil", x => { x.From = D(1).AddMonths(-1); x.To = D(1); });
            two.Groups.Select(x => x.Heading).ShouldBe(new[] { D(1).AddMonths(-1).ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture), MonthName });
            two.Groups.Select(x => x.Rows.Count).ShouldBe(new[] { 1, 3 });
        });
    }

    [Fact]
    public async Task A_limited_user_sees_only_their_lines_in_every_regulatory_report()
    {
        var tenant = await NewTenantAsync("reg-reports-limited");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedMixedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, s.B.RouteId));
            await AsUserAsync(user, async () =>
            {
                foreach (var key in Keys)
                {
                    var result = await OfMonthAsync(key);
                    var ids = Column(result, "id").Select(x => (string)x!).Distinct().ToList();
                    string.Join(",", ids).ShouldBe("W-1", key);
                    result.Notes.Contains($"{MonthName}: this statement is partial. It holds only the wells you can see.").ShouldBeTrue(key);
                    result.Notes.Any(x => x.Contains("Bluff North")).ShouldBeFalse(key);
                }

                Lines(await OfMonthAsync("regulatory-oil")).ShouldBe(new[] { $"{MonthName} | 08 | W-1 | Arroyo State # 1 | Oil | Arroyo Central |  | 150 | 188 | 38 | 90 | 210" });
            });
        });
    }

    [Fact]
    public async Task The_reports_are_a_group_of_their_own_take_an_operator_and_need_production()
    {
        var tenant = await NewTenantAsync("reg-reports-list");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedMixedAsync();
            var list = (await Reports.GetListAsync()).Where(x => x.Group == ReportGroup.Regulatory).ToList();
            list.Select(x => (x.Key, x.Title)).ShouldBe(new[]
            {
                ("regulatory-dispositions", "Dispositions by code"), ("regulatory-gas", "Monthly gas statement"), ("regulatory-oil", "Monthly oil statement")
            });
            list.ShouldAllBe(x => x.Dates == ReportDates.MonthRange && x.Filters.SequenceEqual(new[] { "operator" }));

            Lines(await OfMonthAsync("regulatory-oil", Guid.NewGuid())).ShouldBeEmpty();
            Lines(await OfMonthAsync("regulatory-oil", s.B.OperatorId)).Count.ShouldBe(3);

            using (Permissions.Deny(WellStrapPermissions.Production.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => OfMonthAsync("regulatory-oil"));
                (await Reports.GetListAsync()).ShouldNotContain(x => x.Group == ReportGroup.Regulatory);
            }
        });
    }
}
