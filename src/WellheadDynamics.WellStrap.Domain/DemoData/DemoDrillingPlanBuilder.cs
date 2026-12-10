using System;
using System.Collections.Generic;
using System.Linq;
using WellheadDynamics.WellStrap.Drilling;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Plans a finished drilling job for two demo wells: surface hole, surface casing, production hole in
/// two bits, logs and production casing, each day with a full time log, a mud check and costs. Every
/// name and figure is made up here; the same wells always give the same plan.
/// </summary>
public static class DemoDrillingPlanBuilder
{
    public const int JobCount = 2;

    /// <summary>The operations a plan's time logs name, all of them among the defaults a tenant starts with.</summary>
    public static readonly string[] Operations =
    {
        "Rig up and rig down", "Drilling", "Circulating", "Tripping", "Surveying", "Rig service", "Running casing", "Cementing", "Waiting on cement",
        "Nipple up BOP", "Testing BOP", "Logging"
    };

    /// <summary>The expense items a plan's costs name, with the drilling class each is given when it has none.</summary>
    public static readonly (string Name, DrillingClass Class)[] ExpenseItems =
    {
        ("Rig day rate", DrillingClass.IntangibleDrilling), ("Mud and chemicals", DrillingClass.IntangibleDrilling), ("Fuel", DrillingClass.IntangibleDrilling),
        ("Supervision", DrillingClass.IntangibleDrilling), ("Rental tools", DrillingClass.IntangibleDrilling), ("Cementing", DrillingClass.IntangibleDrilling),
        ("Open-hole logging", DrillingClass.IntangibleDrilling), ("Casing", DrillingClass.TangibleDrilling),
        ("Wellhead and surface equipment", DrillingClass.TangibleDrilling)
    };

    private static readonly (string Contractor, string Rig, string Supervisor)[] Rigs =
    {
        ("Caprock Drilling Co.", "Rig 14", "R. Castellanos"), ("High Plains Drilling", "Rig 7", "D. Whitfield")
    };

    private static decimal Tens(decimal feet) => Math.Round(feet / 10, 0, MidpointRounding.AwayFromZero) * 10;

    private static TimeOnly T(int hour, int minute = 0) => new(hour, minute);

    private static string Ft(decimal depth) => depth.ToString("#,0");

    public static DemoDrillingPlan Build(IReadOnlyList<DemoDrillingWell> wells)
    {
        // A well with one wellbore and a known depth has a hole a single job could have drilled.
        var chosen = wells.Where(x => x.Wellbores == 1 && x.TotalDepth is >= 2000)
            .OrderBy(x => x.LeaseName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.WellNumber.Length).ThenBy(x => x.WellNumber, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.WellId)
            .Take(JobCount).ToList();
        return new DemoDrillingPlan(chosen.Select(Job).ToList());
    }

    private static DemoDrillingJob Job(DemoDrillingWell well, int index)
    {
        var (contractor, rig, supervisor) = Rigs[index % Rigs.Length];
        var td = Math.Round(well.TotalDepth!.Value, 0, MidpointRounding.AwayFromZero);
        var surface = Math.Clamp(Tens(td * 0.22m), 400, 2500);
        var count = 9 + (index * 2 + (int)(td / 100)) % 4;

        // The production hole is drilled over every day from the fourth to the one before last, slower as it deepens.
        var productionDays = count - 4;
        var weights = Enumerable.Range(0, productionDays).Select(j => productionDays - j * 0.5m).ToList();
        var production = new List<decimal>();
        var drilled = 0m;
        for (var j = 0; j < productionDays; j++)
        {
            drilled += weights[j];
            production.Add(j == productionDays - 1 ? td : surface + Tens((td - surface) * drilled / weights.Sum()));
        }

        var firstDay = Tens(surface * 0.45m);
        var depths = new List<decimal> { firstDay, surface, surface };
        depths.AddRange(production);
        depths.Add(td);

        var secondBitDays = (int)Math.Ceiling(productionDays * 0.6m);
        var tripDay = 3 + secondBitDays - 1;
        var tdDay = count - 2;
        var bits = new List<DemoDrillingBit>
        {
            new(1, 12.25m, "Caprock Bits", "Tricone, mill tooth", $"CB-{4400 + index * 31 + 1}", 0, surface),
            new(2, 7.875m, "Caprock Bits", "PDC, 6 blade", $"CB-{4400 + index * 31 + 2}", surface, depths[tripDay]),
            new(3, 7.875m, "Caprock Bits", "PDC, 7 blade", $"CB-{4400 + index * 31 + 3}", depths[tripDay], td)
        };

        var last = well.FirstProduction.AddDays(-21);
        var first = last.AddDays(-(count - 1));
        var days = new List<DemoDrillingDay>();
        for (var i = 0; i < count; i++)
        {
            var depth = depths[i];
            var before = i == 0 ? 0 : depths[i - 1];
            var made = depth - before;
            var bit = i < 2 ? 1 : i <= tripDay ? 2 : 3;
            var hole = bit == 1 ? "12-1/4 in" : "7-7/8 in";
            List<DemoLogLine> lines;
            string present, summary;
            if (i == 0)
            {
                lines = new() { new(T(12), "Rig up and rig down", "Move in and rig up. Mix spud mud."), new(T(6), "Drilling", $"Spud. Drill {hole} hole to {Ft(depth)} ft", depth) };
                (present, summary) = ($"Drilling {hole} surface hole", $"Rigged up and spudded. Drilled to {Ft(depth)} ft.");
            }
            else if (i == 1)
            {
                lines = new()
                {
                    new(T(20), "Drilling", $"Drill {hole} hole {Ft(before)} to {Ft(depth)} ft", depth), new(T(22), "Circulating", "Circulate hole clean"),
                    new(T(6), "Tripping", "Trip out to run surface casing")
                };
                (present, summary) = ("Tripping out to run casing", $"Drilled surface hole to {Ft(depth)} ft and circulated clean.");
            }
            else if (i == 2)
            {
                lines = new()
                {
                    new(T(14), "Running casing", $"Run 8-5/8 in surface casing to {Ft(depth)} ft"), new(T(18), "Cementing", "Cement surface casing. Cement to surface."),
                    new(T(6), "Waiting on cement", "Wait on cement")
                };
                (present, summary) = ("Waiting on cement", $"Ran and cemented 8-5/8 in casing at {Ft(depth)} ft.");
            }
            else if (i == 3)
            {
                lines = new()
                {
                    new(T(12), "Nipple up BOP", "Cut off, weld on head, nipple up BOP"), new(T(15), "Testing BOP", "Test BOP and casing"),
                    new(T(17), "Tripping", "Trip in with bit 2. Drill out cement and shoe."), new(T(6), "Drilling", $"Drill {hole} hole {Ft(before)} to {Ft(depth)} ft", depth)
                };
                (present, summary) = ($"Drilling {hole} hole", $"Nippled up and tested BOP. Drilled out and on to {Ft(depth)} ft.");
            }
            else if (i == tripDay)
            {
                lines = new()
                {
                    new(T(20), "Drilling", $"Drill {hole} hole {Ft(before)} to {Ft(depth)} ft", depth), new(T(21), "Circulating", "Circulate bottoms up"),
                    new(T(6), "Tripping", "Trip for bit. Pick up bit 3 and trip in.")
                };
                (present, summary) = ("Tripping in with bit 3", $"Drilled to {Ft(depth)} ft. Penetration rate fell off; tripped for bit.");
            }
            else if (i == tdDay)
            {
                lines = new()
                {
                    new(T(16), "Drilling", $"Drill {hole} hole {Ft(before)} to {Ft(depth)} ft, total depth", depth), new(T(18), "Circulating", "Circulate and condition mud for logs"),
                    new(T(22), "Tripping", "Trip out for logs"), new(T(6), "Logging", "Rig up loggers. Run open-hole logs.")
                };
                (present, summary) = ("Logging", $"Reached total depth of {Ft(depth)} ft. Circulated, tripped out and logged.");
            }
            else if (i == count - 1)
            {
                lines = new()
                {
                    new(T(18), "Running casing", $"Run 5-1/2 in production casing to {Ft(depth)} ft"), new(T(22), "Cementing", "Cement production casing"),
                    new(T(6), "Rig up and rig down", "Set slips, nipple down. Release rig.")
                };
                (present, summary) = ("Rig released", "Ran and cemented 5-1/2 in production casing. Rig released.");
            }
            else
            {
                var mid = Tens(before + made * 0.37m);
                var late = Tens(before + made * 0.72m);
                lines = new()
                {
                    new(T(14, 30), "Drilling", $"Drill {hole} hole {Ft(before)} to {Ft(mid)} ft", mid), new(T(15), "Surveying", $"Survey at {Ft(mid - 30)} ft"),
                    new(T(23), "Drilling", $"Drill {Ft(mid)} to {Ft(late)} ft", late), new(T(23, 30), "Rig service", "Service rig"),
                    new(T(6), "Drilling", $"Drill {Ft(late)} to {Ft(depth)} ft", depth)
                };
                (present, summary) = ($"Drilling {hole} hole at {Ft(depth)} ft", $"Drilled {Ft(before)} to {Ft(depth)} ft with one survey and a rig service.");
            }

            var ends = lines.Select(x => DrillingRules.EndMinutes(DrillingDay.DefaultStart, x.To)).ToList();
            var hours = DrillingRules.Hours(ends);
            var drilling = lines.Select((x, n) => x.Operation == "Drilling" ? hours[n] : 0).Sum();
            var runs = made > 0 && drilling > 0
                ? new List<DemoBitRun> { new(bit, drilling, made, bit == 1 ? 18 + index : 26 + index + i % 3, bit == 1 ? 90 : 68 - i % 4) }
                : new List<DemoBitRun>();

            var costs = new List<DemoDrillingCost>
            {
                new("Rig day rate", 18500m, FromContractor: true), new("Supervision", 1600m), new("Rental tools", 1150m + 12.5m * i), new("Fuel", 2100m + 37.25m * (i % 5))
            };
            if (drilling > 0)
            {
                costs.Add(new("Mud and chemicals", Math.Round(1450m + 0.35m * depth, 2)));
            }

            if (i == 2)
            {
                costs.Add(new("Casing", Math.Round(surface * 28.5m, 2)));
                costs.Add(new("Cementing", 24000m));
            }

            if (i == tdDay)
            {
                costs.Add(new("Open-hole logging", 14500m));
            }

            if (i == count - 1)
            {
                costs.Add(new("Casing", Math.Round(td * 19.75m, 2)));
                costs.Add(new("Cementing", 38500m));
                costs.Add(new("Wellhead and surface equipment", 9800m));
            }

            days.Add(new DemoDrillingDay(
                first.AddDays(i), depth, present, summary, i < 3 ? "Spud mud" : "Fresh water gel", Math.Min(10m, 8.6m + 0.1m * i), 32 + i, lines, runs, costs));
        }

        var spent = days.SelectMany(x => x.Costs).Sum(x => x.Amount);
        return new DemoDrillingJob(
            well.WellId, well.WellboreId, "Drill new well", contractor, rig, supervisor, td, $"D-{first:yy}{index + 1:00}",
            Math.Ceiling(spent * 1.08m / 1000) * 1000, first, first.AddDays(tdDay), days, bits);
    }
}
