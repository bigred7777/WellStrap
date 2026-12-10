using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Volo.Abp;
using WellheadDynamics.WellStrap.Reports;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports;

/// <summary>The parts of running a report that need no database: arranging rows, and settling dates.</summary>
public class ReportEngineTests
{
    private static readonly ReportColumn[] Columns =
    {
        new("name", "Name"), new("oil", "Oil", ColumnType.Number, 2, Total: true), new("days", "Days", ColumnType.Integer, Total: true),
        new("depth", "Depth", ColumnType.Number, 1)
    };

    private static ReportRow Row(string? group, string name, decimal? oil, int? days, decimal? depth = null) =>
        new(new object?[] { name, oil, days, depth }, Group: group);

    private static ReportResultDto Fill(IReadOnlyList<ReportRow> rows, int cap = 100)
    {
        var result = new ReportResultDto();
        ReportTable.Fill(result, Columns, rows, cap);
        return result;
    }

    [Fact]
    public void Groups_keep_the_order_their_first_rows_came_in()
    {
        var result = Fill(new[] { Row("North", "a", 1, 1), Row("South", "b", 2, 1), Row("North", "c", 3, 1) });
        result.Groups.Select(x => x.Heading).ShouldBe(new[] { "North", "South" });
        result.Groups[0].Rows.Select(x => x.Cells[0]).ShouldBe(new object?[] { "a", "c" });
    }

    [Fact]
    public void Only_columns_marked_to_add_up_are_totalled_and_empty_cells_add_nothing()
    {
        var result = Fill(new[] { Row("North", "a", 1.25m, 3, 100), Row("North", "b", null, 2, 200), Row("South", "c", 2.5m, null, 300) });
        result.Groups[0].Subtotals.ShouldBe(new object?[] { null, 1.25m, 5L, null });
        result.Groups[1].Subtotals.ShouldBe(new object?[] { null, 2.5m, null, null });
        result.Totals.ShouldBe(new object?[] { null, 3.75m, 5L, null });
    }

    [Fact]
    public void A_report_with_no_groups_has_one_unnamed_group_and_no_subtotals()
    {
        var result = Fill(new[] { Row(null, "a", 1, 1), Row(null, "b", 2, 1) });
        result.Groups.Count.ShouldBe(1);
        result.Groups[0].Heading.ShouldBeNull();
        result.Groups[0].Subtotals.ShouldBeNull();
        result.Totals![1].ShouldBe(3m);
    }

    [Fact]
    public void A_total_is_rounded_to_its_columns_decimals()
    {
        Fill(new[] { Row(null, "a", 0.105m, 1), Row(null, "b", 0.105m, 1) }).Totals![1].ShouldBe(0.21m);
    }

    [Fact]
    public void Over_the_cap_rows_are_cut_and_the_totals_are_still_of_everything()
    {
        var rows = Enumerable.Range(1, 7).Select(i => Row(i <= 4 ? "North" : "South", $"r{i}", 1, 1)).ToList();
        var result = Fill(rows, cap: 5);
        result.RowCount.ShouldBe(7);
        result.ShownCount.ShouldBe(5);
        result.CutOff.ShouldBeTrue();
        result.Groups.Select(x => x.Rows.Count).ShouldBe(new[] { 4, 1 });
        result.Groups[1].RowCount.ShouldBe(3);
        result.Groups[1].Subtotals![1].ShouldBe(3m);
        result.Totals![1].ShouldBe(7m);

        // A group none of whose rows fit is not shown as an empty heading.
        Fill(rows, cap: 4).Groups.Select(x => x.Heading).ShouldBe(new[] { "North" });
    }

    [Fact]
    public void Nothing_found_is_no_groups_and_no_totals()
    {
        var result = Fill(Array.Empty<ReportRow>());
        result.Groups.ShouldBeEmpty();
        result.Totals.ShouldBeNull();
        result.RowCount.ShouldBe(0);
        result.CutOff.ShouldBeFalse();
    }

    private static readonly DateOnly Today = new(2026, 12, 9);

    private static (DateOnly, DateOnly) Dates(ReportDates dates, string? from, string? to) =>
        ReportDatesRule.Resolve(dates, from == null ? null : DateOnly.Parse(from), to == null ? null : DateOnly.Parse(to), Today);

    [Fact]
    public void Dates_left_out_are_filled_in()
    {
        Dates(ReportDates.Range, null, null).ShouldBe((new DateOnly(2026, 12, 1), Today));
        Dates(ReportDates.Day, null, null).ShouldBe((Today, Today));
        Dates(ReportDates.AsOf, null, "2026-11-30").ShouldBe((new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 30)));
        Dates(ReportDates.MonthRange, null, null).ShouldBe((new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 31)));
        Dates(ReportDates.Range, "2026-11-20", null).ShouldBe((new DateOnly(2026, 11, 20), Today));
    }

    [Fact]
    public void A_range_includes_both_ends_and_a_month_range_covers_whole_months()
    {
        Dates(ReportDates.Range, "2026-12-03", "2026-12-03").ShouldBe((new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 3)));
        Dates(ReportDates.MonthRange, "2026-02-17", "2026-04-02").ShouldBe((new DateOnly(2026, 2, 1), new DateOnly(2026, 4, 30)));
    }

    [Fact]
    public void An_end_before_the_start_and_too_long_a_period_are_refused()
    {
        Should.Throw<BusinessException>(() => Dates(ReportDates.Range, "2026-12-03", "2026-12-02")).Code.ShouldBe(ReportDatesRule.EndBeforeStart);
        Should.Throw<BusinessException>(() => Dates(ReportDates.MonthRange, "2026-12-03", "2026-11-02")).Code.ShouldBe(ReportDatesRule.EndBeforeStart);

        // 366 days is the most; one more is refused. Sixty months likewise.
        Dates(ReportDates.Range, "2025-12-09", "2026-12-09").ShouldBe((new DateOnly(2025, 12, 9), Today));
        Should.Throw<BusinessException>(() => Dates(ReportDates.Range, "2025-12-08", "2026-12-09")).Code.ShouldBe(ReportDatesRule.RangeTooLong);
        Dates(ReportDates.MonthRange, "2022-01-15", "2026-12-01").Item1.ShouldBe(new DateOnly(2022, 1, 1));
        Should.Throw<BusinessException>(() => Dates(ReportDates.MonthRange, "2021-12-15", "2026-12-01")).Code.ShouldBe(ReportDatesRule.RangeTooLong);
    }

    [Fact]
    public void Dates_are_put_in_words()
    {
        ReportDatesRule.Describe(ReportDates.Range, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3)).ShouldBe("Dec 1 to Dec 3, 2026");
        ReportDatesRule.Describe(ReportDates.Range, new DateOnly(2025, 12, 30), new DateOnly(2026, 1, 2)).ShouldBe("Dec 30, 2025 to Jan 2, 2026");
        ReportDatesRule.Describe(ReportDates.Range, Today, Today).ShouldBe("Dec 9, 2026");
        ReportDatesRule.Describe(ReportDates.AsOf, Today, Today).ShouldBe("As of Dec 9, 2026");
        ReportDatesRule.Describe(ReportDates.MonthRange, new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 31)).ShouldBe("Oct 2026 to Dec 2026");
        ReportDatesRule.Describe(ReportDates.None, Today, Today).ShouldBeNull();
    }

    [Fact]
    public void Well_numbers_sort_as_people_read_them()
    {
        new[] { "10H", "2", "10", "1A", "1", "B" }.OrderBy(x => x, WellNumberOrder.Instance).ShouldBe(new[] { "1", "1A", "2", "10", "10H", "B" });
    }

    [Fact]
    public void A_percent_column_in_a_total_comes_from_the_sums_not_from_the_rows()
    {
        var columns = new ReportColumn[]
        {
            new("name", "Name"), new("made", "Made", ColumnType.Number, 2, Total: true), new("target", "Target", ColumnType.Number, 2, Total: true),
            new("percent", "%", ColumnType.Number, 1, PercentOf: ("made", "target"))
        };
        ReportRow Line(string group, decimal? made, decimal? target, decimal? percent) => new(new object?[] { "x", made, target, percent }, Group: group);
        var result = new ReportResultDto();
        ReportTable.Fill(result, columns, new[] { Line("A", 96.21m, 89.10m, 108.0m), Line("A", 133.98m, 136.13m, 98.4m), Line("B", 58.02m, 84.53m, 68.6m), Line("C", 5m, 0m, null), Line("D", null, null, null) }, 100);

        // 230.19 of 225.23, not the average of 108.0 and 98.4.
        result.Groups[0].Subtotals.ShouldBe(new object?[] { null, 230.19m, 225.23m, 102.2m });
        result.Groups[2].Subtotals.ShouldBe(new object?[] { null, 5m, 0m, null });
        result.Groups[3].Subtotals.ShouldBe(new object?[] { null, null, null, null });
        result.Totals.ShouldBe(new object?[] { null, 293.21m, 309.76m, 94.7m });
    }
}
