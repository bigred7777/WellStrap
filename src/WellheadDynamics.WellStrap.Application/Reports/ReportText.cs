using System;
using System.Collections.Generic;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Reports;

/// <summary>How reports write things, the same as the screens do.</summary>
public static class ReportText
{
    /// <summary>An API number with its dashes: 30-015-91234, with the sidetrack and event parts when it has them.</summary>
    public static string? Api(string? digits)
    {
        if (digits.IsNullOrWhiteSpace() || digits!.Length < 10)
        {
            return digits.IsNullOrWhiteSpace() ? null : digits;
        }

        var parts = new List<string> { digits[..2], digits[2..5], digits[5..10] };
        if (digits.Length >= 12)
        {
            parts.Add(digits[10..12]);
        }

        if (digits.Length >= 14)
        {
            parts.Add(digits[12..14]);
        }

        return string.Join("-", parts);
    }

    /// <summary>A wellbore as it is headed on the well's page: "Wellbore 2 · Sidetrack".</summary>
    public static string Wellbore(Wellbore bore) => bore.Name.IsNullOrWhiteSpace() ? $"Wellbore {bore.Number}" : $"Wellbore {bore.Number} · {bore.Name}";

    /// <summary>Nothing rather than an empty text, so an empty cell is empty.</summary>
    public static string? NullIfEmpty(this string text) => text.Length == 0 ? null : text;

    public static string YesNo(bool value) => value ? "Yes" : "No";

    public static decimal? Round(decimal? value, int decimals) => value == null ? null : Math.Round(value.Value, decimals);
}
