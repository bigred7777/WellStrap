using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WellheadDynamics.WellStrap.Wells;

public enum WellCheckKind
{
    DeeperThanTotalDepth = 1,
    LargerThanHole = 2,
    LargerThanOuterCasing = 3,
    PerforationOutsideCasing = 4,
    MainPipeWithoutDiameter = 5,
    StationBelowTotalDepth = 6,
    SidetrackTiedInAtSurface = 7
}

/// <summary>Something about a well's downhole records that looks wrong. It never stops a save.</summary>
public record WellCheck(WellCheckKind Kind, string RecordType, Guid RecordId, Guid WellboreId, string Message);

// What the checker looks at: plain values, with "in the hole" and "open" already decided for the date in question.

public record WellSnapshot(IReadOnlyList<WellboreSnapshot> Wellbores);

public record WellboreSnapshot(
    Guid Id,
    decimal? TotalDepth,
    IReadOnlyList<StringSnapshot> Strings,
    IReadOnlyList<HoleSnapshot> HoleSections,
    IReadOnlyList<CementSnapshot> CementJobs,
    IReadOnlyList<PerforationSnapshot> Perforations,
    IReadOnlyList<PlugSnapshot> Plugs,
    SurveySnapshot? Survey = null);

/// <summary>The wellbore's definitive survey, as far as the checks care: how deep it goes, and whether a sidetrack could be placed on its parent.</summary>
public record SurveySnapshot(Guid Id, decimal? DeepestStation, bool TiedInAtSurface);

public record StringSnapshot(
    Guid Id, string TypeName, StringKind Kind, int TypeOrder, bool IsInHole, decimal Top, decimal? Bottom,
    IReadOnlyList<ComponentSnapshot> Components);

public record ComponentSnapshot(
    Guid Id, string TypeName, bool IsMainPipe, decimal Top, decimal Bottom, decimal? OutsideDiameter, decimal? InsideDiameter);

public record HoleSnapshot(decimal Top, decimal Bottom, decimal Diameter);

public record CementSnapshot(Guid Id, decimal Bottom);

public record PerforationSnapshot(Guid Id, bool IsOpen, bool IsOpenHole, decimal Top, decimal Bottom);

public record PlugSnapshot(Guid Id, string TypeName, bool IsInHole, decimal Top, decimal? Bottom);

/// <summary>
/// Looks over a well's downhole records for depths and sizes that do not fit together.
/// A check runs only when the numbers it needs are recorded, and only on what is in the hole.
/// </summary>
public static class WellChecker
{
    public const string StringRecord = "string";
    public const string ComponentRecord = "component";
    public const string CementJobRecord = "cementJob";
    public const string PerforationRecord = "perforation";
    public const string PlugRecord = "plug";
    public const string SurveyRecord = "survey";

    public static IReadOnlyList<WellCheck> Check(WellSnapshot snapshot)
    {
        var found = new List<WellCheck>();
        foreach (var bore in snapshot.Wellbores)
        {
            var inHole = bore.Strings.Where(x => x.IsInHole).ToList();
            var casing = inHole.Where(x => x.Kind is StringKind.Casing or StringKind.Liner).ToList();

            CheckTotalDepth(bore, inHole, found);
            CheckCasingSizes(bore, casing, found);
            CheckPerforations(bore, casing, found);

            if (bore.Survey is { } survey)
            {
                if (bore.TotalDepth is { } totalDepth && survey.DeepestStation > totalDepth)
                {
                    found.Add(new WellCheck(WellCheckKind.StationBelowTotalDepth, SurveyRecord, survey.Id, bore.Id,
                        $"The definitive survey has a station at {Feet(survey.DeepestStation.Value)}, below the wellbore's total depth of {Feet(totalDepth)}."));
                }

                if (survey.TiedInAtSurface)
                {
                    found.Add(new WellCheck(WellCheckKind.SidetrackTiedInAtSurface, SurveyRecord, survey.Id, bore.Id,
                        "This sidetrack's path is worked out from the wellhead, not from its parent: it needs a kick-off point, and its parent a definitive survey with azimuths."));
                }
            }

            foreach (var s in inHole)
            {
                foreach (var c in s.Components.Where(x => x.IsMainPipe && x.OutsideDiameter == null))
                {
                    found.Add(new WellCheck(WellCheckKind.MainPipeWithoutDiameter, ComponentRecord, c.Id, bore.Id,
                        $"{c.TypeName} in the {Lower(s.TypeName)} string has no outside diameter, so it cannot be drawn to scale."));
                }
            }
        }

        return found;
    }

    private static void CheckTotalDepth(WellboreSnapshot bore, List<StringSnapshot> inHole, List<WellCheck> found)
    {
        if (bore.TotalDepth is not { } totalDepth)
        {
            return;
        }

        string Below(decimal depth) => $"{Feet(depth)}, below the wellbore's total depth of {Feet(totalDepth)}.";

        foreach (var s in inHole.Where(x => x.Bottom > totalDepth))
        {
            found.Add(new WellCheck(WellCheckKind.DeeperThanTotalDepth, StringRecord, s.Id, bore.Id,
                $"{s.TypeName} reaches {Below(s.Bottom!.Value)}"));
        }

        foreach (var job in bore.CementJobs.Where(x => x.Bottom > totalDepth))
        {
            found.Add(new WellCheck(WellCheckKind.DeeperThanTotalDepth, CementJobRecord, job.Id, bore.Id,
                $"A cement job reaches {Below(job.Bottom)}"));
        }

        foreach (var perforation in bore.Perforations.Where(x => x.IsOpen && x.Bottom > totalDepth))
        {
            found.Add(new WellCheck(WellCheckKind.DeeperThanTotalDepth, PerforationRecord, perforation.Id, bore.Id,
                $"A perforation reaches {Below(perforation.Bottom)}"));
        }

        foreach (var plug in bore.Plugs.Where(x => x.IsInHole && Math.Max(x.Top, x.Bottom ?? x.Top) > totalDepth))
        {
            found.Add(new WellCheck(WellCheckKind.DeeperThanTotalDepth, PlugRecord, plug.Id, bore.Id,
                $"{plug.TypeName} is at {Below(Math.Max(plug.Top, plug.Bottom ?? plug.Top))}"));
        }
    }

    private static void CheckCasingSizes(WellboreSnapshot bore, List<StringSnapshot> casing, List<WellCheck> found)
    {
        foreach (var s in casing)
        {
            foreach (var c in s.Components.Where(x => x.OutsideDiameter != null))
            {
                var outside = c.OutsideDiameter!.Value;

                var tightHole = bore.HoleSections.Where(h => Overlap(c.Top, c.Bottom, h.Top, h.Bottom)).OrderBy(h => h.Diameter).FirstOrDefault();
                if (tightHole != null && outside > tightHole.Diameter)
                {
                    found.Add(new WellCheck(WellCheckKind.LargerThanHole, ComponentRecord, c.Id, bore.Id,
                        $"{c.TypeName} in the {Lower(s.TypeName)} string is {Inches(outside)} across, larger than the {Inches(tightHole.Diameter)} hole it sits in."));
                }

                // Only strings that sort before this one are outside it: surface casing is outside production casing.
                var around = casing
                    .Where(o => o.Id != s.Id && o.TypeOrder < s.TypeOrder)
                    .SelectMany(o => o.Components.Where(x => x.InsideDiameter != null && Overlap(c.Top, c.Bottom, x.Top, x.Bottom))
                        .Select(x => new { String = o, Inside = x.InsideDiameter!.Value }))
                    .OrderBy(x => x.Inside)
                    .FirstOrDefault();
                if (around != null && outside >= around.Inside)
                {
                    found.Add(new WellCheck(WellCheckKind.LargerThanOuterCasing, ComponentRecord, c.Id, bore.Id,
                        $"{c.TypeName} in the {Lower(s.TypeName)} string is {Inches(outside)} across and cannot fit inside the {Lower(around.String.TypeName)}, which is {Inches(around.Inside)} inside."));
                }
            }
        }
    }

    private static void CheckPerforations(WellboreSnapshot bore, List<StringSnapshot> casing, List<WellCheck> found)
    {
        var cased = casing.Where(x => x.Bottom != null).ToList();
        if (cased.Count == 0)
        {
            // No casing is recorded for this wellbore, so there is nothing to compare against.
            return;
        }

        foreach (var perforation in bore.Perforations.Where(x => x.IsOpen && !x.IsOpenHole))
        {
            if (!cased.Any(s => s.Top <= perforation.Top && s.Bottom >= perforation.Bottom))
            {
                found.Add(new WellCheck(WellCheckKind.PerforationOutsideCasing, PerforationRecord, perforation.Id, bore.Id,
                    $"The perforation at {Feet(perforation.Top)} to {Feet(perforation.Bottom)} is not inside any casing or liner string and is not marked open hole."));
            }
        }
    }

    /// <summary>Whether two depth ranges share any length. A zero-length item counts where it sits.</summary>
    private static bool Overlap(decimal top, decimal bottom, decimal otherTop, decimal otherBottom)
    {
        return top == bottom ? otherTop <= top && top <= otherBottom && otherTop < otherBottom : top < otherBottom && otherTop < bottom;
    }

    private static string Feet(decimal value) => value.ToString("#,0.##", CultureInfo.InvariantCulture) + " ft";

    private static string Inches(decimal value) => value.ToString("0.###", CultureInfo.InvariantCulture) + " in";

    private static string Lower(string name) => name.Length == 0 ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
