using System;
using Volo.Abp;

namespace WellheadDynamics.WellStrap.Reports;

/// <summary>Turns the dates a report was asked for into the days it covers, or refuses them.</summary>
public static class ReportDatesRule
{
    public const string EndBeforeStart = "WellStrap:Reports:EndBeforeStart";
    public const string RangeTooLong = "WellStrap:Reports:RangeTooLong";

    public static DateOnly MonthStart(DateOnly date) => new(date.Year, date.Month, 1);

    public static DateOnly MonthEnd(DateOnly date) => MonthStart(date).AddMonths(1).AddDays(-1);

    /// <summary>
    /// The first and last day covered, both included. Dates left out are filled in: this month so far for
    /// a range, today for a day, this month and the two before for months. A month range covers whole
    /// months whatever days were given.
    /// </summary>
    public static (DateOnly From, DateOnly To) Resolve(ReportDates dates, DateOnly? from, DateOnly? to, DateOnly today)
    {
        switch (dates)
        {
            case ReportDates.None:
                return (today, today);
            case ReportDates.AsOf:
            case ReportDates.Day:
                var day = to ?? from ?? today;
                return (day, day);
            case ReportDates.Range:
            {
                var last = to ?? today;
                var first = from ?? (to == null ? MonthStart(today) : MonthStart(last));
                Check(first, last);
                if (last.DayNumber - first.DayNumber + 1 > ReportConsts.MaxDays)
                {
                    throw new BusinessException(RangeTooLong);
                }

                return (first, last);
            }
            default:
            {
                var last = MonthEnd(to ?? today);
                var first = MonthStart(from ?? MonthStart(last).AddMonths(-2));
                Check(first, last);
                if ((last.Year - first.Year) * 12 + last.Month - first.Month + 1 > ReportConsts.MaxMonths)
                {
                    throw new BusinessException(RangeTooLong);
                }

                return (first, last);
            }
        }
    }

    private static void Check(DateOnly first, DateOnly last)
    {
        if (last < first)
        {
            throw new BusinessException(EndBeforeStart);
        }
    }

    private static string Long(DateOnly date) => date.ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The days covered, in words: "Dec 1 to Dec 3, 2026", "As of Dec 9, 2026", "Oct 2026 to Dec 2026".</summary>
    public static string? Describe(ReportDates dates, DateOnly from, DateOnly to)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        switch (dates)
        {
            case ReportDates.None:
                return null;
            case ReportDates.AsOf:
                return $"As of {Long(to)}";
            case ReportDates.Day:
                return Long(to);
            case ReportDates.Range:
                if (from == to)
                {
                    return Long(to);
                }

                return from.Year == to.Year ? $"{from.ToString("MMM d", culture)} to {Long(to)}" : $"{Long(from)} to {Long(to)}";
            default:
                var (first, last) = (from.ToString("MMM yyyy", culture), to.ToString("MMM yyyy", culture));
                return first == last ? first : $"{first} to {last}";
        }
    }
}
