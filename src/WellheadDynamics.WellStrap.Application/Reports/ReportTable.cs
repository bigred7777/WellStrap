using System;
using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.Reports;

/// <summary>Arranges a report's rows into groups with subtotals and a total, and cuts what is shown to a cap.</summary>
public static class ReportTable
{
    /// <summary>
    /// Groups keep the order their first rows came in. Totals are of every row, shown or not, and only
    /// of columns marked to add up; a cell with nothing in it adds nothing, and a column where no row
    /// had anything totals to nothing rather than to zero.
    /// </summary>
    public static void Fill(ReportResultDto result, IReadOnlyList<ReportColumn> columns, IReadOnlyList<ReportRow> rows, int cap)
    {
        var adds = columns.Any(x => x.Total || x.PercentOf != null);
        var groups = new List<(string? Heading, List<ReportRow> Rows)>();
        var byHeading = new Dictionary<string, int>();
        foreach (var row in rows)
        {
            var heading = row.Group ?? "";
            if (!byHeading.TryGetValue(heading, out var index))
            {
                index = groups.Count;
                byHeading[heading] = index;
                groups.Add((row.Group, new List<ReportRow>()));
            }

            groups[index].Rows.Add(row);
        }

        var grouped = groups.Any(x => x.Heading != null);
        var left = cap;
        foreach (var (heading, groupRows) in groups)
        {
            var shown = groupRows.Take(Math.Max(left, 0)).ToList();
            left -= shown.Count;
            // A group none of whose rows fit is left out whole; the count and the note say rows are missing.
            if (shown.Count == 0 && groupRows.Count > 0 && result.Groups.Count > 0)
            {
                continue;
            }

            result.Groups.Add(new ReportGroupDto
            {
                Heading = heading,
                Rows = shown.Select(x => new ReportRowDto { Cells = x.Cells, Note = x.Note }).ToList(),
                Subtotals = adds && grouped ? Sum(columns, groupRows) : null,
                RowCount = groupRows.Count
            });
        }

        result.RowCount = rows.Count;
        result.ShownCount = result.Groups.Sum(x => x.Rows.Count);
        result.CutOff = result.ShownCount < result.RowCount;
        result.Totals = adds && rows.Count > 0 ? Sum(columns, rows) : null;
    }

    private static int IndexOf(IReadOnlyList<ReportColumn> columns, string key)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Key == key)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"No report column is called '{key}'.");
    }

    private static object?[] Sum(IReadOnlyList<ReportColumn> columns, IReadOnlyCollection<ReportRow> rows)
    {
        var sums = new object?[columns.Count];
        for (var i = 0; i < columns.Count; i++)
        {
            if (!columns[i].Total)
            {
                continue;
            }

            decimal? sum = null;
            foreach (var row in rows)
            {
                var cell = i < row.Cells.Length ? row.Cells[i] : null;
                if (cell != null)
                {
                    sum = (sum ?? 0) + Convert.ToDecimal(cell, System.Globalization.CultureInfo.InvariantCulture);
                }
            }

            sums[i] = sum == null ? null : columns[i].Type == ColumnType.Integer ? (object)(long)sum.Value : Math.Round(sum.Value, columns[i].Decimals);
        }

        // A percentage of a total is the summed figure over the summed target.
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].PercentOf is not { } of)
            {
                continue;
            }

            decimal? Of(string key) => sums[IndexOf(columns, key)] is { } value ? Convert.ToDecimal(value, System.Globalization.CultureInfo.InvariantCulture) : null;
            var (made, target) = (Of(of.Made), Of(of.Target));
            sums[i] = made == null || target is null or 0 ? null : Math.Round(made.Value / target.Value * 100, columns[i].Decimals, MidpointRounding.AwayFromZero);
        }

        return sums;
    }
}
