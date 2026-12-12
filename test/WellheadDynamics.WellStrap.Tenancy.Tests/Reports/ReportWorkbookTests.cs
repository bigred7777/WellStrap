using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Shouldly;
using WellheadDynamics.WellStrap.Reports;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports;

public class ReportWorkbookTests : ReportTestBase
{
    private static readonly ReportColumn[] Columns =
    {
        new("date", "Date", ColumnType.Date), new("oil", "Oil (bbl)", ColumnType.Number, 2, Total: true), new("days", "Days", ColumnType.Integer, Total: true),
        new("month", "Month", ColumnType.Month), new("comments", "Comments")
    };

    private static ReportResultDto Result(IReadOnlyList<ReportRow> rows, int cap = 1000, string? groupLabel = "Battery")
    {
        var result = new ReportResultDto
        {
            Info = new ReportInfoDto
            {
                Key = "daily-production", Title = "Daily production", GroupLabel = groupLabel,
                Columns = Columns.Select(x => new ReportColumnDto { Key = x.Key, Label = x.Label, Type = x.Type, Decimals = x.Decimals, Total = x.Total }).ToList()
            },
            RanAt = new DateTime(2026, 12, 9, 23, 44, 0, DateTimeKind.Utc), RanAtText = "Dec 9, 2026 5:44 PM CST", FiltersText = "Dec 1 to Dec 3, 2026 · Route: North Loop",
            Dates = ReportDates.Range, From = new DateOnly(2026, 12, 1), To = new DateOnly(2026, 12, 3)
        };
        ReportTable.Fill(result, Columns, rows, cap);
        return result;
    }

    private static ReportRow Row(string? group, int day, decimal? oil, string? comments = null, string? note = null) =>
        new(new object?[] { new DateOnly(2026, 12, day), oil, 1, new DateOnly(2026, 12, 1), comments }, Group: group, Note: note);

    private static IXLWorksheet Open(byte[] bytes) => new XLWorkbook(new MemoryStream(bytes)).Worksheets.First();

    private static byte[] Write(ReportResultDto result) => ReportWorkbook.Write(result, "Caprock Ridge Energy", "admin");

    [Fact]
    public void The_sheet_has_a_heading_a_frozen_header_typed_cells_and_totals_as_values()
    {
        var sheet = Open(Write(Result(new[]
        {
            Row("Mesa Verde Central", 1, 25.72m), Row("Mesa Verde Central", 2, 24.9m, "Tank 2 not gauged", "est."),
            Row("Cottonwood North", 1, 41m)
        })));

        sheet.Name.ShouldBe("Daily production");
        sheet.Cell(1, 1).GetString().ShouldBe("Daily production");
        sheet.Cell(2, 1).GetString().ShouldBe("Caprock Ridge Energy · Dec 1 to Dec 3, 2026 · Route: North Loop");
        sheet.Cell(3, 1).GetString().ShouldBe("Run Dec 9, 2026 5:44 PM CST by admin");
        sheet.Cell(4, 1).IsEmpty().ShouldBeTrue();
        sheet.Row(5).CellsUsed().Select(x => x.GetString()).ShouldBe(new[] { "Battery", "Date", "Oil (bbl)", "Days", "Month", "Comments", "Note" });
        sheet.SheetView.SplitRow.ShouldBe(5);

        // The group's name is on every row, so the sheet can be sorted and filtered.
        sheet.Cell(6, 1).GetString().ShouldBe("Mesa Verde Central");
        sheet.Cell(7, 1).GetString().ShouldBe("Mesa Verde Central");
        sheet.Cell(6, 2).DataType.ShouldBe(XLDataType.DateTime);
        sheet.Cell(6, 2).GetDateTime().ShouldBe(new DateTime(2026, 12, 1));
        sheet.Cell(6, 3).DataType.ShouldBe(XLDataType.Number);
        sheet.Cell(6, 3).GetDouble().ShouldBe(25.72);
        sheet.Cell(6, 3).Style.NumberFormat.Format.ShouldBe("#,##0.00");
        sheet.Cell(6, 4).Style.NumberFormat.Format.ShouldBe("#,##0");
        sheet.Cell(6, 5).GetDateTime().ShouldBe(new DateTime(2026, 12, 1));
        sheet.Cell(6, 5).Style.NumberFormat.Format.ShouldBe("mmm yyyy");
        sheet.Cell(7, 6).GetString().ShouldBe("Tank 2 not gauged");
        sheet.Cell(7, 7).GetString().ShouldBe("est.");

        sheet.Cell(8, 1).GetString().ShouldBe("Mesa Verde Central total");
        sheet.Cell(8, 3).HasFormula.ShouldBeFalse();
        sheet.Cell(8, 3).GetDouble().ShouldBe(50.62);
        sheet.Cell(8, 4).GetDouble().ShouldBe(2);
        sheet.Cell(9, 1).GetString().ShouldBe("Cottonwood North");
        sheet.Cell(10, 1).GetString().ShouldBe("Cottonwood North total");
        sheet.Cell(11, 1).GetString().ShouldBe("Total");
        sheet.Cell(11, 3).GetDouble().ShouldBe(91.62);
        sheet.LastRowUsed()!.RowNumber().ShouldBe(11);
    }

    [Theory]
    [InlineData("=1+1")]
    [InlineData("+cmd|' /C calc'!A0")]
    [InlineData("-2+3")]
    [InlineData("@SUM(1,2)")]
    [InlineData("=HYPERLINK(\"http://example.test\",\"click\")")]
    public void What_someone_typed_is_written_as_text_never_as_a_formula(string typed)
    {
        var sheet = Open(Write(Result(new[] { Row("B", 1, 1m, typed) })));
        var cell = sheet.Cell(6, 6);
        cell.HasFormula.ShouldBeFalse();
        cell.DataType.ShouldBe(XLDataType.Text);
        cell.GetString().ShouldBe(typed);
    }

    [Fact]
    public void Long_and_awkward_text_comes_back_as_it_went_in()
    {
        var text = new string('x', 5000) + " naïve — \"quoted\" <b>&</b>\nsecond line";
        var sheet = Open(Write(Result(new[] { Row("B", 1, 1m, text), Row("B", 2, 1m, "bell\u0007 and null\u0000 dropped") })));
        sheet.Cell(6, 6).GetString().ShouldBe(text);
        sheet.Cell(7, 6).GetString().ShouldBe("bell and null dropped");
    }

    [Fact]
    public void An_ungrouped_report_has_no_group_column_and_an_empty_one_still_opens()
    {
        var flat = Open(Write(Result(new[] { Row(null, 1, 2m), Row(null, 2, 3m) }, groupLabel: null)));
        flat.Row(5).CellsUsed().Select(x => x.GetString()).ShouldBe(new[] { "Date", "Oil (bbl)", "Days", "Month", "Comments" });
        flat.Cell(8, 1).GetString().ShouldBe("Total");
        flat.Cell(8, 2).GetDouble().ShouldBe(5);

        var empty = Open(Write(Result(Array.Empty<ReportRow>())));
        empty.Row(5).CellsUsed().Count().ShouldBe(6);
        empty.Cell(6, 1).GetString().ShouldBe("Nothing found.");
    }

    [Fact]
    public void A_workbook_cut_short_says_so_and_its_totals_are_still_of_everything()
    {
        var rows = Enumerable.Range(1, 25).Select(i => Row("B", 1 + i % 28, 1m)).ToList();
        var sheet = Open(Write(Result(rows, cap: 10)));
        sheet.Cell(4, 1).GetString().ShouldBe("Only the first 10 of 25 rows are in this workbook.");
        sheet.Cell(16, 1).GetString().ShouldBe("B total");
        sheet.Cell(16, 3).GetDouble().ShouldBe(25);
    }

    [Fact]
    public void The_file_is_named_for_the_report_and_its_dates_in_plain_characters()
    {
        var (d1, d3) = (new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3));
        ReportWorkbook.FileName("Meter volumes, daily", ReportDates.Range, d1, d3).ShouldBe("Meter volumes daily 2026-12-01 to 2026-12-03.xlsx");
        ReportWorkbook.FileName("Stock on hand", ReportDates.Day, d3, d3).ShouldBe("Stock on hand 2026-12-03.xlsx");
        ReportWorkbook.FileName("Well list", ReportDates.None, null, null).ShouldBe("Well list.xlsx");
        ReportWorkbook.FileName("Injection monthly", ReportDates.MonthRange, new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 31)).ShouldBe("Injection monthly 2026-10 to 2026-12.xlsx");
        ReportWorkbook.FileName("Tests: \"A/B\" & <more>?", ReportDates.None, null, null).ShouldBe("Tests AB more.xlsx");
        ReportWorkbook.FileName("Pozo número 5 – niño", ReportDates.None, null, null).ShouldBe("Pozo número 5 niño.xlsx");
        ReportWorkbook.FileName("///", ReportDates.None, null, null).ShouldBe("Report.xlsx");
    }

    [Fact]
    public async Task Downloading_runs_the_same_report_into_a_workbook_with_more_rows_than_the_screen()
    {
        var tenant = await NewTenantAsync("rp-download");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            await AddWellAsync(b, "2", leaseId: b.Lease2Id);

            var file = await Reports.DownloadAsync(new RunReportDto { Key = "well-list", LeaseId = b.Lease2Id });
            file.FileName.ShouldBe("Well list.xlsx");
            file.ContentType.ShouldBe("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            using var memory = new MemoryStream();
            await file.GetStream().CopyToAsync(memory);
            var sheet = Open(memory.ToArray());
            sheet.Cell(2, 1).GetString().ShouldEndWith("Lease: Bluff Unit");
            sheet.Cell(5, 1).GetString().ShouldBe("Lease");
            sheet.Cell(6, 1).GetString().ShouldBe("Bluff Unit");
            sheet.Cell(6, 2).GetString().ShouldBe("2");
            sheet.LastRowUsed()!.RowNumber().ShouldBe(6);
        });
    }

    [Fact]
    public void A_report_that_is_a_sheet_of_facts_carries_them_on_a_second_sheet()
    {
        var result = Result(new[] { Row("Tubing · run Jun 2, 2024", 1, 1m) }, groupLabel: "Section");
        result.Sheet = new ReportSheetDto
        {
            Heading = "Arroyo State # 1", Subheading = "As of Dec 9, 2026",
            Facts = { new ReportFactDto { Label = "Total depth", Value = "6,240 ft" }, new ReportFactDto { Label = "Status", Value = "=Active" } },
            Sections = { new ReportSectionDto { Title = "Tubing · run Jun 2, 2024" }, new ReportSectionDto { Title = "Rods", EmptyText = "None in the hole." } }
        };

        var book = new XLWorkbook(new MemoryStream(Write(result)));
        book.Worksheets.Select(x => x.Name).ShouldBe(new[] { "Daily production", "Well" });
        var facts = book.Worksheet("Well");
        facts.Cell(1, 1).GetString().ShouldBe("Arroyo State # 1");
        facts.Cell(2, 1).GetString().ShouldBe("As of Dec 9, 2026");
        facts.Cell(4, 1).GetString().ShouldBe("Total depth");
        facts.Cell(4, 2).GetString().ShouldBe("6,240 ft");
        facts.Cell(5, 2).HasFormula.ShouldBeFalse();
        facts.Cell(5, 2).GetString().ShouldBe("=Active");
        // Sections with nothing in them are said, so their absence from the rows is not read as an oversight.
        facts.Cell(7, 1).GetString().ShouldBe("Rods");
        facts.Cell(7, 2).GetString().ShouldBe("None in the hole.");
    }

    [Fact]
    public void A_reports_notes_are_written_under_its_totals()
    {
        var result = Result(new[] { Row("B", 1, 2m), Row("B", 2, 3m) });
        result.Notes.Add("1 well has no interest entered and is not in the net totals.");
        result.Notes.Add("A second note.");
        var sheet = Open(Write(result));
        sheet.Cell(9, 1).GetString().ShouldBe("Total");
        sheet.Cell(11, 1).GetString().ShouldBe("1 well has no interest entered and is not in the net totals.");
        sheet.Cell(12, 1).GetString().ShouldBe("A second note.");
        Open(Write(Result(new[] { Row("B", 1, 2m) }))).Cell(9, 1).GetString().ShouldBe("");
    }
}
