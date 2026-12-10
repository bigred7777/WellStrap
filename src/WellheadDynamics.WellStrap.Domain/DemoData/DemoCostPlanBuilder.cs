using System;
using System.Collections.Generic;
using System.Linq;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Plans what the demo rig jobs cost, so an event's Costs card, the AFE and the job cost reports have
/// something to show: three to six lines a day, about a dozen AFEs of which two are overspent, and one
/// AFE carried by two jobs. Everything is worked out from the jobs as they are; nothing is random, and
/// every name and figure is made up.
/// </summary>
public static class DemoCostPlanBuilder
{
    /// <summary>How many jobs get an AFE, when there are that many. The last two share a number.</summary>
    public const int AfeJobs = 13;

    public const decimal RigRate = 350m;

    public static readonly DemoServiceCompany[] Companies =
    {
        new("Llano Well Service", "Llano", "V-1042", "555-0142"),
        new("Caprock Rig Co.", "Caprock", "V-1077", "555-0177"),
        new("High Plains Pulling", "High Plains", "V-1103", "555-0103")
    };

    /// <summary>Which of the AFEs, counted from the first, are overspent.</summary>
    private static readonly int[] Over = { 2, 7 };

    public static DemoCostPlan Build(IReadOnlyList<DemoRigJob> rigJobs)
    {
        // In an order that does not depend on how the events were read.
        var jobs = rigJobs.OrderBy(x => x.Date).ThenBy(x => x.EventId).ToList();

        // The AFEs go to jobs spread evenly through the two years.
        var afeCount = Math.Min(AfeJobs, jobs.Count);
        var afeOf = new Dictionary<int, int>();
        for (var n = 0; n < afeCount; n++)
        {
            afeOf[(int)((long)n * jobs.Count / afeCount)] = n;
        }

        var planned = new List<DemoJobCosts>();
        var spentBefore = 0m;
        for (var i = 0; i < jobs.Count; i++)
        {
            var job = jobs[i];
            var days = job.Days.OrderBy(x => x.WorkDate).Select((day, d) => new DemoCostDay(day.WorkDate, Lines(job, i, day, d, d == job.Days.Count - 1))).ToList();
            var spent = days.SelectMany(x => x.Lines).Sum(x => x.Amount);

            string? number = null;
            decimal? amount = null;
            var expenseClass = ExpenseClass.LeaseOperating;
            if (afeOf.TryGetValue(i, out var n))
            {
                expenseClass = job.Summary.Contains("casing", StringComparison.OrdinalIgnoreCase) || n % 4 == 3 ? ExpenseClass.Capital : ExpenseClass.Workover;
                var sharesPrevious = afeCount == AfeJobs && n == AfeJobs - 1;
                var sharedLater = afeCount == AfeJobs && n == AfeJobs - 2;
                number = $"W-{2600 + (sharesPrevious ? n - 1 : n) * 7 + 4}";
                if (!sharesPrevious)
                {
                    // To the next five hundred above a fifth more than was spent; the overspent ones a fifth under.
                    // The job that shares its AFE is budgeted for twice the work, which leaves room for the other.
                    var budget = Over.Contains(n) ? spent * 0.8m : sharedLater ? spent * 3m : spent * 1.2m;
                    amount = Over.Contains(n) ? Math.Max(500, Math.Floor(budget / 500) * 500) : Math.Ceiling(budget / 500) * 500;
                }
                else if (planned.Count > 0)
                {
                    // Keep the pair inside its one budget whatever the second job came to.
                    var first = planned.FindLastIndex(x => x.AfeNumber == number);
                    if (first >= 0 && planned[first].AfeAmount <= spentBefore + spent)
                    {
                        planned[first] = planned[first] with { AfeAmount = Math.Ceiling((spentBefore + spent) * 1.2m / 500) * 500 };
                    }
                }

                spentBefore = spent;
            }

            planned.Add(new DemoJobCosts(job.EventId, expenseClass, number, amount, days));
        }

        return new DemoCostPlan(Companies.ToList(), planned);
    }

    /// <summary>Three to six lines: the rig, supervision and trucking every day; the part on the first; chemicals and hot oil now and then.</summary>
    private static List<DemoCostLine> Lines(DemoRigJob job, int i, DemoRigDay day, int d, bool last)
    {
        var rig = Companies[i % Companies.Length].Name;
        var hours = day.Hours is > 0 ? day.Hours.Value : 8m;
        var lines = new List<DemoCostLine>
        {
            new("Rig time", Math.Round(hours * RigRate, 2), rig, $"{hours:0.##} h at ${RigRate:0}"),
            new("Supervision", d == 0 ? 800m : 400m, null, null),
            new("Trucking", 450m + 50m * ((i + d) % 5), (i + d) % 2 == 0 ? Companies[(i + 1) % Companies.Length].Name : null, null)
        };

        if (d == 0)
        {
            var (item, cost, note) = Part(job.Summary, i);
            lines.Add(new DemoCostLine(item, cost, null, note));
        }

        if ((i + d) % 2 == 0)
        {
            lines.Add(new DemoCostLine("Chemicals", 275m + 25m * (i % 7), null, null));
        }

        // Now and then the old pump's core is worth something back: a credit.
        if (last && d > 0 && i % 4 == 1 && job.Summary.Contains("pump", StringComparison.OrdinalIgnoreCase))
        {
            lines.Add(new DemoCostLine("Downhole pump", -(600m + 150m * (i % 5)), null, "Credit for the old pump's core"));
        }
        else if ((i + d) % 3 == 0)
        {
            lines.Add(new DemoCostLine("Hot oil", 650m + 0.5m * (i % 4), null, null));
        }

        return lines;
    }

    private static (string Item, decimal Cost, string Note) Part(string summary, int i)
    {
        bool Has(string word) => summary.Contains(word, StringComparison.OrdinalIgnoreCase);
        var step = 310.25m * (i % 9);
        if (Has("pump"))
        {
            return ("Downhole pump", 4200m + step, "Insert pump");
        }

        if (Has("rod"))
        {
            return ("Rods", 900m + 155.5m * (i % 9), $"{6 + i % 12} replaced");
        }

        if (Has("tubing"))
        {
            return ("Tubing", 2400m + step, $"{2 + i % 8} joints");
        }

        return Has("casing") ? ("Cementing", 9800m + step * 4, "Squeeze") : ("Rental tools", 1250m + step, "Power swivel and tongs");
    }
}
