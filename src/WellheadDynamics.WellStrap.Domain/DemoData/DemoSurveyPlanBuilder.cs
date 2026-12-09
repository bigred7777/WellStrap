using System;
using System.Collections.Generic;
using System.Linq;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Wells.Surveys;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Plans a handful of directional surveys for the demo wells, so the Surveys tab, the true vertical
/// depths and the schematic along the path have something to show: a vertical well measured by
/// inclination only, a deviated well, and two horizontal wells each with a plan and a survey that wanders
/// a little off it. One of the horizontals is the sidetrack, whose parent gets a survey too so that the
/// sidetrack can be placed on it. Everything is worked out from the wells' own depths; nothing is random.
/// </summary>
public static class DemoSurveyPlanBuilder
{
    public const string Company = "Ridgeline Directional";

    /// <summary>The wells on the first lease that carry the inclination-only and the deviated survey.</summary>
    public const string InclinationOnlyCase = "4";
    public const string DeviatedCase = "3";

    private const decimal LateralLength = 5000;
    private const decimal BuildLength = 900;

    public static DemoSurveyPlan Build(DemoDataPlan wells)
    {
        var surveys = new List<DemoSurvey>();
        var first = wells.Leases.FirstOrDefault(x => x.Name == DemoDataPlanBuilder.CaseLease);
        if (first == null)
        {
            return new DemoSurveyPlan(surveys);
        }

        DemoSurvey Survey(DemoLease lease, DemoWell well, int bore, int daysBefore, SurveyType type, bool definitive, decimal? section, List<StationValues> stations) =>
            new(lease.Name, well.WellNumber, bore, Started(well.Wellbores[bore - 1]).AddDays(-daysBefore), type, Company, definitive, section, stations);

        // The sidetracked well: a near-vertical original hole, and a horizontal sidetrack kicked off from it.
        var sidetracked = first.Wells.FirstOrDefault(x => x.Wellbores.Any(b => b.ParentNumber != null && b.IsHorizontal && b.KickOffPoint != null));
        if (sidetracked != null)
        {
            var number = sidetracked.Wellbores.FindIndex(x => x.ParentNumber != null && x.IsHorizontal) + 1;
            var bore = sidetracked.Wellbores[number - 1];
            var parent = sidetracked.Wellbores[bore.ParentNumber!.Value - 1];
            if (bore.TotalDepth != null && parent.TotalDepth != null)
            {
                surveys.Add(Survey(first, sidetracked, bore.ParentNumber.Value, 20, SurveyType.Gyro, true, null, NearVertical(parent.TotalDepth.Value, 140, true)));
                var landing = Math.Max(bore.KickOffPoint!.Value + BuildLength, bore.TotalDepth.Value - LateralLength);
                surveys.Add(Survey(first, sidetracked, number, 75, SurveyType.Plan, false, 355,
                    Horizontal(bore.KickOffPoint.Value, landing, bore.TotalDepth.Value, 355, 0, fromKickOff: true)));
                surveys.Add(Survey(first, sidetracked, number, 30, SurveyType.Mwd, true, 355,
                    Horizontal(bore.KickOffPoint.Value, landing, bore.TotalDepth.Value, 355, 1, fromKickOff: true)));
            }
        }

        // Another horizontal well, drilled as one from the start.
        var other = wells.Leases
            .SelectMany(lease => lease.Wells.Select(well => (lease, well)))
            .FirstOrDefault(x => x.well != sidetracked && x.well.Wellbores.Count == 1 && x.well.Wellbores[0].IsHorizontal
                                 && x.well.Wellbores[0].TotalDepth > LateralLength + BuildLength + 1500);
        if (other.well != null)
        {
            var depth = other.well.Wellbores[0].TotalDepth!.Value;
            var landing = Math.Floor((depth - LateralLength) / 100) * 100;
            surveys.Add(Survey(other.lease, other.well, 1, 75, SurveyType.Plan, false, 178, Horizontal(landing - BuildLength, landing, depth, 178, 0, false)));
            surveys.Add(Survey(other.lease, other.well, 1, 30, SurveyType.Mwd, true, 178, Horizontal(landing - BuildLength, landing, depth, 178, 1, false)));
        }

        var deviated = first.Wells.FirstOrDefault(x => x.WellNumber == DeviatedCase && x.Wellbores[0].TotalDepth > 4000);
        if (deviated != null)
        {
            surveys.Add(Survey(first, deviated, 1, 20, SurveyType.Gyro, true, null, Deviated(deviated.Wellbores[0].TotalDepth!.Value)));
        }

        var vertical = first.Wells.FirstOrDefault(x => x.WellNumber == InclinationOnlyCase && x.Wellbores[0].TotalDepth > 1000);
        if (vertical != null)
        {
            surveys.Add(Survey(first, vertical, 1, 20, SurveyType.InclinationOnly, true, null, NearVertical(vertical.Wellbores[0].TotalDepth!.Value, 0, false)));
        }

        return new DemoSurveyPlan(surveys);
    }

    /// <summary>When the wellbore's first completion began: surveys are dated a little before it.</summary>
    private static DateOnly Started(DemoWellbore bore) =>
        bore.Completions.SelectMany(x => x.Assignments).Select(x => x.EffectiveDate).DefaultIfEmpty(new DateOnly(2015, 1, 1)).Min();

    private static decimal Two(double value) => Math.Round((decimal)value, 2);

    /// <summary>A station every 500 ft, drifting slowly off vertical to no more than three degrees.</summary>
    private static List<StationValues> NearVertical(decimal totalDepth, decimal azimuth, bool withAzimuth)
    {
        var stations = new List<StationValues>();
        var most = withAzimuth ? 1.8 : 3.0;
        for (decimal depth = 0; depth <= totalDepth; depth += 500)
        {
            var inclination = depth == 0 ? 0 : Math.Round((decimal)(most * (double)(depth / totalDepth)) * 4) / 4 + 0.25m;
            stations.Add(new StationValues(depth, depth == 0 ? 0 : Math.Min(inclination, (decimal)most + 0.25m), withAzimuth ? Two((double)azimuth + 6 * Math.Sin((double)depth / 900)) : null));
        }

        return stations;
    }

    /// <summary>Vertical to 1500 ft, building three degrees per 100 ft to 35 degrees, and holding that to the bottom.</summary>
    private static List<StationValues> Deviated(decimal totalDepth)
    {
        var stations = new List<StationValues> { new(0, 0, 0), new(500, 0.25m, 62), new(1000, 0.5m, 62), new(1500, 0.5m, 62) };
        var inclination = 0.5m;
        for (decimal depth = 1600; depth <= totalDepth; depth += depth < 2700 ? 100 : 250)
        {
            inclination = Math.Min(35, inclination + (depth < 2700 ? 3 : 0));
            stations.Add(new StationValues(depth, inclination + Two(0.4 * Math.Sin((double)depth / 450)), Two(62 + 1.2 * Math.Sin((double)depth / 700))));
        }

        return stations;
    }

    /// <summary>
    /// Down to the kick-off point, round the curve to level at the landing depth, and along the lateral to
    /// just short of total depth, heading the way given. With no wander it is the plan; with wander it is
    /// what was drilled: a degree or so either side, enough to see against the plan.
    /// </summary>
    private static List<StationValues> Horizontal(decimal kickOff, decimal landing, decimal totalDepth, double heading, double wander, bool fromKickOff)
    {
        var stations = new List<StationValues>();
        if (!fromKickOff)
        {
            for (decimal depth = 0; depth < kickOff; depth += 500)
            {
                stations.Add(new StationValues(depth, depth == 0 ? 0 : Two(0.3 + 0.2 * wander), Two(heading)));
            }

            stations.Add(new StationValues(kickOff, Two(0.3 + 0.2 * wander), Two(heading)));
        }

        var last = Math.Floor((totalDepth - 20) / 100) * 100;
        for (var depth = kickOff + 100; depth <= last; depth += 100)
        {
            var along = (double)depth;
            var built = depth >= landing ? 90 : 90 * (double)((depth - kickOff) / (landing - kickOff));
            var inclination = built + (depth >= landing ? 0.6 : 0.3) * wander * Math.Sin(along / 370);
            stations.Add(new StationValues(depth, Two(Math.Max(0.1, inclination)), Two(heading + 1.5 * wander * Math.Sin(along / 800))));
        }

        return stations;
    }
}
