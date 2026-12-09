using System;
using System.Linq;
using System.Text.Json;
using Shouldly;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Wells.Surveys;
using Xunit;

namespace WellheadDynamics.WellStrap.DemoData;

public class DemoSurveyPlanBuilderTests
{
    private static readonly DateOnly Today = new(2026, 12, 7);
    private static readonly DemoDataPlan Wells = DemoDataPlanBuilder.Build(Today);
    private static readonly DemoSurveyPlan Plan = DemoSurveyPlanBuilder.Build(Wells);

    private static Trajectory Path(DemoSurvey survey) =>
        Trajectory.Calculate(survey.Stations.Select(x => new StationInput((double)x.MeasuredDepth, (double)x.Inclination, (double?)x.Azimuth)).ToList());

    private static DemoWellbore Bore(DemoSurvey survey) =>
        Wells.Leases.Single(x => x.Name == survey.LeaseName).Wells.Single(x => x.WellNumber == survey.WellNumber).Wellbores[survey.WellboreNumber - 1];

    [Fact]
    public void The_plan_is_the_same_every_time()
    {
        JsonSerializer.Serialize(DemoSurveyPlanBuilder.Build(DemoDataPlanBuilder.Build(Today))).ShouldBe(JsonSerializer.Serialize(Plan));
    }

    [Fact]
    public void Every_survey_is_on_a_demo_wellbore_and_keeps_the_rules()
    {
        Plan.Surveys.ShouldNotBeEmpty();
        foreach (var survey in Plan.Surveys)
        {
            var bore = Bore(survey);
            survey.Stations.Count.ShouldBeGreaterThan(3);
            survey.Stations.Select(x => x.MeasuredDepth).ShouldBeUnique();
            survey.Stations.Select(x => x.MeasuredDepth).ShouldBe(survey.Stations.Select(x => x.MeasuredDepth).OrderBy(x => x));
            survey.Stations.ShouldAllBe(x => x.MeasuredDepth >= 0 && x.Inclination >= 0 && x.Inclination <= 180);
            survey.Stations.ShouldAllBe(x => x.Azimuth == null || (x.Azimuth >= 0 && x.Azimuth < 360));
            // No station past total depth: the demo should not start with a warning of its own making.
            survey.Stations.Last().MeasuredDepth.ShouldBeLessThanOrEqualTo(bore.TotalDepth!.Value);
            if (survey.Type == SurveyType.InclinationOnly)
            {
                survey.Stations.ShouldAllBe(x => x.Azimuth == null);
            }
            else
            {
                survey.Stations.ShouldAllBe(x => x.Azimuth != null || x.Inclination == 0);
            }

            (survey.IsDefinitive && survey.Type == SurveyType.Plan).ShouldBeFalse();
        }

        // One definitive survey at most on a wellbore.
        Plan.Surveys.Where(x => x.IsDefinitive).GroupBy(x => (x.LeaseName, x.WellNumber, x.WellboreNumber)).ShouldAllBe(x => x.Count() == 1);
    }

    [Fact]
    public void It_has_a_vertical_well_measured_by_inclination_only()
    {
        var survey = Plan.Surveys.Single(x => x.Type == SurveyType.InclinationOnly);
        survey.IsDefinitive.ShouldBeTrue();
        Bore(survey).IsHorizontal.ShouldBeFalse();
        survey.Stations.Max(x => x.Inclination).ShouldBeInRange(2m, 3.5m);
        Path(survey).HasPositions.ShouldBeFalse();
    }

    [Fact]
    public void It_has_a_deviated_well_that_builds_and_holds()
    {
        var survey = Plan.Surveys.Single(x => x.Type == SurveyType.Gyro && x.Stations.Max(s => s.Inclination) > 20);
        survey.IsDefinitive.ShouldBeTrue();
        survey.Stations.Max(x => x.Inclination).ShouldBeInRange(33m, 37m);
        survey.Stations.Last().Inclination.ShouldBeInRange(33m, 37m);
        var path = Path(survey);
        path.HasPositions.ShouldBeTrue();
        path.Summary!.LandsAbout.ShouldBeNull();
        path.Summary.GreatestDogleg!.Value.ShouldBeLessThan(4.5);
    }

    [Fact]
    public void It_has_two_horizontal_wells_each_with_a_plan_and_a_survey_close_to_it()
    {
        var actual = Plan.Surveys.Where(x => x.Type == SurveyType.Mwd).ToList();
        actual.Count.ShouldBe(2);
        foreach (var survey in actual)
        {
            survey.IsDefinitive.ShouldBeTrue();
            var bore = Bore(survey);
            bore.IsHorizontal.ShouldBeTrue();
            var plan = Plan.Surveys.Single(x =>
                x.Type == SurveyType.Plan && (x.LeaseName, x.WellNumber, x.WellboreNumber) == (survey.LeaseName, survey.WellNumber, survey.WellboreNumber));
            plan.IsDefinitive.ShouldBeFalse();
            plan.SurveyDate.ShouldBeLessThan(survey.SurveyDate);

            // Both are read here from the wellhead, which is near enough for a comparison between the two.
            var (planned, drilled) = (Path(plan), Path(survey));
            drilled.Summary!.LandsAbout.ShouldNotBeNull();
            drilled.Summary.LateralLength!.Value.ShouldBeGreaterThan(1000);
            drilled.Summary.GreatestDogleg!.Value.ShouldBeLessThan(14);
            foreach (var station in drilled.Stations)
            {
                var want = planned.At(station.MeasuredDepth);
                var off = Math.Sqrt(Math.Pow(station.Tvd - want.Tvd, 2) + Math.Pow(station.North!.Value - want.North!.Value, 2)
                                    + Math.Pow(station.East!.Value - want.East!.Value, 2));
                off.ShouldBeLessThan(150, $"{survey.WellNumber} at {station.MeasuredDepth}");
            }

            // It wanders, though: a survey that sat exactly on its plan would show nothing.
            drilled.Stations.Max(x => Math.Abs(x.East!.Value - planned.At(x.MeasuredDepth).East!.Value)).ShouldBeGreaterThan(5);
            // The last station stops short of total depth, so the toe is a projection.
            (bore.TotalDepth!.Value - survey.Stations.Last().MeasuredDepth).ShouldBeInRange(20m, 150m);
        }
    }

    [Fact]
    public void One_of_them_is_a_sidetrack_that_starts_at_its_kick_off_point_on_a_surveyed_parent()
    {
        var sidetrack = Plan.Surveys.Single(x => x.Type == SurveyType.Mwd && Bore(x).ParentNumber != null);
        var bore = Bore(sidetrack);
        sidetrack.Stations.First().MeasuredDepth.ShouldBeGreaterThan(bore.KickOffPoint!.Value);
        (sidetrack.Stations.First().MeasuredDepth - bore.KickOffPoint.Value).ShouldBeLessThanOrEqualTo(100);

        // Its parent has a definitive survey with directions, so the sidetrack can be placed on it.
        var parent = Plan.Surveys.Single(x =>
            x.IsDefinitive && (x.LeaseName, x.WellNumber) == (sidetrack.LeaseName, sidetrack.WellNumber) && x.WellboreNumber == bore.ParentNumber);
        parent.Type.ShouldBe(SurveyType.Gyro);
        Path(parent).HasPositions.ShouldBeTrue();
        parent.Stations.Last().MeasuredDepth.ShouldBeGreaterThanOrEqualTo(bore.KickOffPoint.Value);
        parent.Stations.Max(x => x.Inclination).ShouldBeLessThan(3);

        // The other horizontal well is not a sidetrack.
        Plan.Surveys.Count(x => x.Type == SurveyType.Mwd && Bore(x).ParentNumber == null).ShouldBe(1);
    }
}
