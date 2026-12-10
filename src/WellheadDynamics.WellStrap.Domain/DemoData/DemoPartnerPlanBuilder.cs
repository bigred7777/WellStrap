using System;
using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Plans who is in each demo well and what some of them are expected to make, so the Partners card, the
/// targets and their reports have something to show. Worked out from the wells as they are; nothing is
/// random, and every name, number and address is made up.
/// </summary>
public static class DemoPartnerPlanBuilder
{
    /// <summary>The operator first, then eleven others.</summary>
    public static readonly DemoPartner[] Partners =
    {
        new(DemoDataPlanBuilder.OperatorName, "Land department", "555-0100", "land@caprockridge.example", "100 Caprock Plaza\nLlano Verde"),
        new("Llano Estacado Minerals", "J. Whitfield", "555-0164", "owners@llanoestacado.example", "PO Box 4\nLlano Verde"),
        new("Dry Fork Partners LP", "R. Alvarez", "555-0131", "ralvarez@dryfork.example", "PO Box 12\nMesa Junction"),
        new("Arroyo Seco Holdings", "M. Okafor", "555-0117", "mokafor@arroyoseco.example", "22 Draw Road\nCottonwood"),
        new("Pecos Bend Royalties", "T. Lindqvist", "555-0152", "office@pecosbend.example", "PO Box 88\nPecos Bend"),
        new("High Mesa Energy Partners", "S. Ramachandran", "555-0143", "jointinterest@highmesa.example", "410 Mesa Street\nLlano Verde"),
        new("Sandhill Royalty Trust", "Trustee", "555-0119", "trustee@sandhilltrust.example", "PO Box 301\nSandhill"),
        new("Cottonwood Draw Resources", "E. Novak", "555-0176", "enovak@cottonwooddraw.example", "8 Rig Row\nCottonwood"),
        new("Red Bluff Oil Company", "D. Castellanos", "555-0128", "land@redbluffoil.example", "77 Bluff Avenue\nRed Bluff"),
        new("Juniper Flat Family Partnership", "A. Juniper", "555-0185", "ajuniper@juniperflat.example", "Route 2 Box 40\nJuniper Flat"),
        new("Playa Lake Exploration", "K. Brandt", "555-0139", "kbrandt@playalake.example", "5 Lake Road\nPlaya"),
        new("Windmill Section Minerals", "L. Abara", "555-0190", "minerals@windmillsection.example", "PO Box 7\nWindmill")
    };

    /// <summary>Which wells, counted from the first, have interests that add up to more than the whole well. Each has three partners.</summary>
    private static readonly int[] Over = { 5, 20 };

    public static DemoPartnerPlan Build(IReadOnlyList<DemoPartnerWell> demoWells, DateOnly today)
    {
        // In an order that does not depend on how the wells were read.
        var wells = demoWells.OrderBy(x => x.LeaseName, StringComparer.Ordinal).ThenBy(x => x.WellNumber, StringComparer.Ordinal).ThenBy(x => x.WellId).ToList();
        var links = new List<DemoWellPartner>();
        for (var i = 0; i < wells.Count; i++)
        {
            links.AddRange(LinksOf(wells[i].WellId, i));
        }

        var targets = new List<DemoTarget>();
        var producing = wells.SelectMany(x => x.Completions.OrderBy(c => c.CompletionId)).Where(x => x.IsProducing && x.Oil is > 0).ToList();
        var targeted = 0;
        for (var j = 0; j < producing.Count; j++)
        {
            if (j % 5 == 2)
            {
                targets.AddRange(TargetsOf(producing[j], targeted++, today));
            }
        }

        return new DemoPartnerPlan(Partners.ToList(), links, targets);
    }

    /// <summary>
    /// One to three partners, the operator always among them. Every tenth well has no interests entered
    /// at all; two wells are mistyped to more than the whole; the rest add up to exactly all of it.
    /// </summary>
    private static IEnumerable<DemoWellPartner> LinksOf(Guid wellId, int i)
    {
        var count = 1 + i % 3;
        var unconfirmed = i % 10 == 7;
        var first = Partners[1 + i % 11].Name;
        var second = Partners[1 + (i + 4) % 11].Name;
        decimal? Share(decimal share) => unconfirmed ? null : share;
        var note = unconfirmed ? "Interest not confirmed" : null;

        yield return new DemoWellPartner(wellId, DemoDataPlanBuilder.OperatorName, Share(count == 1 ? 1m : count == 2 ? 0.75m : 0.625m), unconfirmed ? note : "Operator");
        if (count >= 2)
        {
            yield return new DemoWellPartner(wellId, first, Share(0.25m), note);
        }

        if (count == 3)
        {
            // 16.5% typed for 12.5%: the well then adds up to 104%.
            yield return new DemoWellPartner(wellId, second, Share(Over.Contains(i) ? 0.165m : 0.125m), unconfirmed ? note : i % 9 == 2 ? "Non-consent on the last workover" : null);
        }
    }

    /// <summary>
    /// A target for each of the last four calendar quarters, near what the well has been making, the
    /// current one until changed. One in four has two months of a quarter left without a target.
    /// </summary>
    private static IEnumerable<DemoTarget> TargetsOf(DemoTargetCompletion completion, int n, DateOnly today)
    {
        var current = new DateOnly(today.Year, (today.Month - 1) / 3 * 3 + 1, 1);
        var factors = new[] { 1.10m, 1.05m, 1.00m, 0.97m };
        for (var q = 0; q < 4; q++)
        {
            var from = current.AddMonths(3 * (q - 3));
            DateOnly? to = q == 3 ? null : from.AddMonths(3).AddDays(-1);
            if (q == 1 && n % 4 == 1)
            {
                to = from.AddMonths(1).AddDays(-1);
            }

            decimal? Rate(decimal? rate) => rate == null ? null : Math.Round(rate.Value * factors[q], 2, MidpointRounding.AwayFromZero);
            yield return new DemoTarget(
                completion.CompletionId, from, to, Rate(completion.Oil), Rate(completion.Water), Rate(completion.Gas), $"{from.Year} Q{(from.Month - 1) / 3 + 1} budget");
        }
    }
}
