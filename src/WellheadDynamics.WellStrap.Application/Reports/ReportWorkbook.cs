using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ClosedXML.Excel;

namespace WellheadDynamics.WellStrap.Reports;

/// <summary>
/// Writes a report's result as an Excel workbook: one flat sheet a person can sort, filter and add
/// up. Dates are dates and numbers are numbers. Text is always written as text, whatever it starts
/// with: a comment someone typed must never arrive in a spreadsheet as a formula.
/// </summary>
public static class ReportWorkbook
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private const int HeaderRow = 5;
    private static readonly CultureInfo Plain = CultureInfo.InvariantCulture;

    public static byte[] Write(ReportResultDto result, string? tenantName, string? userName)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add(SheetName(result.Info.Title));
        var columns = result.Info.Columns;
        var grouped = result.Info.GroupLabel != null;
        var notes = result.Groups.Any(g => g.Rows.Any(r => !r.Note.IsNullOrWhiteSpace()));
        var first = grouped ? 2 : 1;

        Text(sheet.Cell(1, 1), result.Info.Title).Style.Font.SetBold().Font.SetFontSize(14);
        Text(sheet.Cell(2, 1), string.Join(" · ", new[] { tenantName, result.FiltersText }.Where(x => !x.IsNullOrWhiteSpace())));
        Text(sheet.Cell(3, 1), $"Run {result.RanAt.ToString("MMM d, yyyy h:mm tt", Plain)}{(userName.IsNullOrWhiteSpace() ? "" : $" by {userName}")}");
        if (result.CutOff)
        {
            Text(sheet.Cell(4, 1), $"Only the first {result.ShownCount.ToString("#,##0", Plain)} of {result.RowCount.ToString("#,##0", Plain)} rows are in this workbook.")
                .Style.Font.SetBold();
        }

        if (grouped)
        {
            Text(sheet.Cell(HeaderRow, 1), result.Info.GroupLabel);
        }

        for (var i = 0; i < columns.Count; i++)
        {
            Text(sheet.Cell(HeaderRow, first + i), columns[i].Label);
            var column = sheet.Column(first + i);
            switch (columns[i].Type)
            {
                case ColumnType.Date:
                    column.Style.NumberFormat.Format = "m/d/yyyy";
                    break;
                case ColumnType.Month:
                    column.Style.NumberFormat.Format = "mmm yyyy";
                    break;
                case ColumnType.Integer:
                    column.Style.NumberFormat.Format = "#,##0";
                    break;
                case ColumnType.Number:
                    column.Style.NumberFormat.Format = columns[i].Decimals > 0 ? "#,##0." + new string('0', columns[i].Decimals) : "#,##0";
                    break;
            }

            if (columns[i].Type is ColumnType.Integer or ColumnType.Number)
            {
                column.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            }
        }

        if (notes)
        {
            Text(sheet.Cell(HeaderRow, first + columns.Count), "Note");
        }

        var header = sheet.Range(HeaderRow, 1, HeaderRow, first + columns.Count - 1 + (notes ? 1 : 0));
        header.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#E2E8F0"));
        // The heading rows are words, whatever the columns beneath them hold.
        sheet.Range(1, 1, HeaderRow, first + columns.Count).Style.NumberFormat.SetFormat("@").Alignment.SetHorizontal(XLAlignmentHorizontalValues.Left);
        sheet.SheetView.FreezeRows(HeaderRow);

        var at = HeaderRow + 1;
        if (result.RowCount == 0)
        {
            Text(sheet.Cell(at, 1), "Nothing found.");
        }

        void Sums(string label, object?[]? sums)
        {
            if (sums == null)
            {
                return;
            }

            Text(sheet.Cell(at, 1), label);
            for (var i = 0; i < columns.Count; i++)
            {
                // The label takes the first column of a report that has no group column.
                if (!(first == 1 && i == 0))
                {
                    Write(sheet.Cell(at, first + i), sums[i]);
                }
            }

            sheet.Row(at).Style.Font.SetBold();
            at++;
        }

        foreach (var group in result.Groups)
        {
            foreach (var row in group.Rows)
            {
                if (grouped)
                {
                    Text(sheet.Cell(at, 1), group.Heading);
                }

                for (var i = 0; i < columns.Count && i < row.Cells.Length; i++)
                {
                    Write(sheet.Cell(at, first + i), row.Cells[i]);
                }

                if (notes && !row.Note.IsNullOrWhiteSpace())
                {
                    Text(sheet.Cell(at, first + columns.Count), row.Note);
                }

                at++;
            }

            Sums($"{group.Heading} total", grouped ? group.Subtotals : null);
        }

        Sums("Total", result.Totals);

        // What a reader has to know about the totals goes under them.
        var noteAt = at + 1;
        foreach (var note in result.Notes)
        {
            Text(sheet.Cell(noteAt++, 1), note);
        }

        // Widths from the heading and the first rows: sizing to every row of a long report is slow.
        var last = Math.Min(at, HeaderRow + 200);
        foreach (var column in sheet.Columns(1, first + columns.Count))
        {
            column.AdjustToContents(HeaderRow, last, 6, 60);
        }

        if (result.Sheet != null)
        {
            Facts(workbook.Worksheets.Add("Well"), result.Sheet);
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    /// <summary>A second sheet for a report about one thing: what it is, its facts, and the sections that have nothing in them.</summary>
    private static void Facts(IXLWorksheet sheet, ReportSheetDto about)
    {
        Text(sheet.Cell(1, 1), about.Heading).Style.Font.SetBold().Font.SetFontSize(14);
        Text(sheet.Cell(2, 1), about.Subheading);
        var at = 4;
        foreach (var fact in about.Facts)
        {
            Text(sheet.Cell(at, 1), fact.Label).Style.Font.SetBold();
            Text(sheet.Cell(at, 2), fact.Value);
            at++;
        }

        at++;
        foreach (var section in about.Sections.Where(x => x.EmptyText != null))
        {
            Text(sheet.Cell(at, 1), section.Title).Style.Font.SetBold();
            Text(sheet.Cell(at, 2), section.EmptyText);
            at++;
        }

        sheet.Column(1).AdjustToContents(4, Math.Max(at, 4), 10, 50);
        sheet.Column(2).AdjustToContents(4, Math.Max(at, 4), 10, 80);
    }

    /// <summary>The report's title and dates, in letters, digits, spaces, dots, dashes and underscores only.</summary>
    public static string FileName(string title, ReportDates dates, DateOnly? from, DateOnly? to)
    {
        var name = Clean(title);
        if (name.Length == 0)
        {
            name = "Report";
        }

        var when = dates switch
        {
            ReportDates.AsOf or ReportDates.Day when to != null => to.Value.ToString("yyyy-MM-dd", Plain),
            ReportDates.Range when from != null && to != null => $"{from.Value.ToString("yyyy-MM-dd", Plain)} to {to.Value.ToString("yyyy-MM-dd", Plain)}",
            ReportDates.MonthRange when from != null && to != null => $"{from.Value.ToString("yyyy-MM", Plain)} to {to.Value.ToString("yyyy-MM", Plain)}",
            _ => null
        };
        return $"{name}{(when == null ? "" : " " + when)}.xlsx";
    }

    private static string Clean(string text)
    {
        var kept = new string(text.Where(x => char.IsLetterOrDigit(x) || x is ' ' or '.' or '_' or '-').ToArray());
        return string.Join(' ', kept.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim('.', ' ');
    }

    /// <summary>A sheet's name may not hold some characters or run past 31.</summary>
    private static string SheetName(string title)
    {
        var name = Clean(title);
        return name.Length == 0 ? "Report" : name.Length > 31 ? name[..31] : name;
    }

    private static IXLCell Text(IXLCell cell, string? text)
    {
        // Set as a string value: the library stores it as text and never reads it as a formula.
        // Characters a workbook cannot hold are dropped rather than failing the whole file.
        cell.SetValue(Printable(text ?? ""));
        cell.Style.NumberFormat.SetFormat("@");
        return cell;
    }

    private static string Printable(string text)
    {
        if (text.All(x => x >= ' ' || x is '\n' or '\r' or '\t'))
        {
            return text.Length > 32767 ? text[..32767] : text;
        }

        var kept = new StringBuilder(text.Length);
        foreach (var x in text.Where(x => x >= ' ' || x is '\n' or '\r' or '\t'))
        {
            kept.Append(x);
        }

        return kept.Length > 32767 ? kept.ToString(0, 32767) : kept.ToString();
    }

    private static void Write(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                break;
            case DateOnly date:
                cell.SetValue(date.ToDateTime(TimeOnly.MinValue));
                break;
            case DateTime time:
                cell.SetValue(time);
                break;
            case bool flag:
                Text(cell, ReportText.YesNo(flag));
                break;
            case string text:
                Text(cell, text);
                break;
            case sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal:
                cell.SetValue(Convert.ToDouble(value, Plain));
                break;
            default:
                Text(cell, Convert.ToString(value, Plain));
                break;
        }
    }
}
