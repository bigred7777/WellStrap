using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Wells.Surveys;

public class TrajectoryTests
{
    private static StationInput S(double depth, double inclination, double? azimuth = 0) => new(depth, inclination, azimuth);

    private static Trajectory Path(params StationInput[] stations) => Trajectory.Calculate(stations);

    private static void Near(double? actual, double expected, double tolerance = 0.005) =>
        (actual ?? double.NaN).ShouldBe(expected, tolerance);

    /// <summary>Vertical to 1000 ft, then building 10 degrees per 100 ft to 90 degrees at 1900 ft, heading north.</summary>
    private static StationInput[] QuarterCircle() =>
        new[] { S(0, 0), S(1000, 0) }.Concat(Enumerable.Range(1, 9).Select(x => S(1000 + x * 100, x * 10))).ToArray();

    /// <summary>Vertical to 7400 ft, building to 90 degrees by 8300 ft, then a lateral to 13,400 ft, heading east.</summary>
    private static StationInput[] Horizontal() =>
        new[] { S(0, 0, 90), S(7400, 0, 90) }
            .Concat(Enumerable.Range(1, 9).Select(x => S(7400 + x * 100, x * 10, 90)))
            .Concat(Enumerable.Range(1, 51).Select(x => S(8300 + x * 100, 90, 90))).ToArray();

    [Fact]
    public void A_vertical_hole_has_tvd_equal_to_depth()
    {
        var path = Path(S(0, 0), S(5000, 0));
        var last = path.Stations.Last();
        Near(last.Tvd, 5000);
        Near(last.North, 0);
        Near(last.East, 0);
        Near(last.DoglegSeverity, 0);
        last.CourseLength.ShouldBe(5000);
        path.HasPositions.ShouldBeTrue();
    }

    [Fact]
    public void A_straight_slant_follows_cosine_and_sine()
    {
        var path = Path(S(1000, 30, 90), S(2000, 30, 90));
        var (a, b) = (path.Stations[0], path.Stations[1]);
        Near(b.Tvd - a.Tvd, 866.03);
        Near(b.East - a.East, 500.00);
        Near(b.North - a.North, 0);
        Near(b.DoglegSeverity, 0);
    }

    [Fact]
    public void A_quarter_circle_build_has_its_radius()
    {
        // 10 degrees per 100 ft is a circle of radius 100 / (10 * pi / 180) = 572.96 ft.
        var path = Path(QuarterCircle());
        var last = path.Stations.Last();
        Near(last.Tvd, 1000 + 572.96);
        Near(last.North, 572.96);
        Near(last.East, 0);
        path.Stations.Skip(2).ShouldAllBe(x => Math.Abs(x.DoglegSeverity!.Value - 10) < 0.005);
    }

    [Fact]
    public void A_worked_example_is_matched_to_the_hundredth()
    {
        // From 15 deg at azimuth 20 to 25 deg at azimuth 45 over 100 ft.
        // cos(dogleg) = cos(10) - sin(15) sin(25) (1 - cos(25)) = 0.984808 - 0.258819 * 0.422618 * 0.093692 = 0.974560
        // dogleg = 12.9517 deg = 0.226050 rad; ratio factor = (2 / 0.226050) tan(0.113025) = 1.00428
        // dTVD   = 50 (cos15 + cos25) 1.00428            = 50 * 1.872234 * 1.00428 = 94.01
        // dNorth = 50 (sin15 cos20 + sin25 cos45) 1.00428 = 50 * 0.542046 * 1.00428 = 27.22
        // dEast  = 50 (sin15 sin20 + sin25 sin45) 1.00428 = 50 * 0.387357 * 1.00428 = 19.45
        var path = Trajectory.Calculate(new[] { S(3600, 25, 45) }, new TieIn(3500, 15, 20, 0, 0, 0));
        var station = path.Stations.Single();
        Near(station.Tvd, 94.01);
        Near(station.North, 27.22);
        Near(station.East, 19.45);
        Near(station.DoglegSeverity, 12.95);
        station.CourseLength.ShouldBe(100);
    }

    [Fact]
    public void Azimuth_through_north_takes_the_short_way()
    {
        var path = Trajectory.Calculate(new[] { S(1100, 30, 10) }, new TieIn(1000, 30, 350, 0, 0, 0));
        var station = path.Stations.Single();
        // 20 degrees of turn at 30 degrees of inclination is a dogleg of about 9.97 degrees, not 170.
        Near(station.DoglegSeverity, 9.97, 0.02);
        Near(station.East, 0, 0.01);
        station.North!.Value.ShouldBeGreaterThan(49);
    }

    [Fact]
    public void Three_sixty_is_north()
    {
        var a = Path(S(0, 0), S(1000, 20, 360), S(2000, 20, 360)).Stations.Last();
        var b = Path(S(0, 0), S(1000, 20, 0), S(2000, 20, 0)).Stations.Last();
        Near(a.North, b.North!.Value, 1e-6);
        Near(a.East, 0, 1e-6);
    }

    [Fact]
    public void Zero_inclination_needs_no_azimuth()
    {
        var path = Path(S(0, 0, null), S(1000, 0, null), S(1100, 10, 90));
        path.HasPositions.ShouldBeTrue();
        var last = path.Stations.Last();
        last.East!.Value.ShouldBeGreaterThan(8);
        Near(last.North, 0, 1e-6);
        Near(last.DoglegSeverity, 10);
    }

    [Fact]
    public void A_first_station_below_surface_is_tied_in_from_surface()
    {
        var path = Path(S(500, 2, 90));
        var station = path.Stations.Single();
        station.CourseLength.ShouldBe(500);
        // Vertical at surface, 2 degrees at 500 ft: an arc, so a little less than 500 ft deep and a little east.
        station.Tvd.ShouldBeInRange(499.8, 499.99);
        station.East!.Value.ShouldBeInRange(8.6, 8.8);
        Near(path.At(0).Tvd, 0);
        path.At(250).Tvd.ShouldBeInRange(249.9, 250);
    }

    [Fact]
    public void Inclination_only_gives_tvd_and_no_positions()
    {
        var path = Path(S(0, 0, null), S(1000, 2, null), S(2000, 3, null));
        var same = Path(S(0, 0), S(1000, 2), S(2000, 3));
        path.HasPositions.ShouldBeFalse();
        var last = path.Stations.Last();
        Near(last.Tvd, same.Stations.Last().Tvd, 1e-9);
        last.North.ShouldBeNull();
        last.East.ShouldBeNull();
        last.VerticalSection.ShouldBeNull();
        last.ClosureDistance.ShouldBeNull();
        last.DoglegSeverity.ShouldBeNull();
        path.Summary!.GreatestDogleg.ShouldBeNull();
        path.Summary.GreatestInclination.ShouldBe(3);
        var point = path.At(1500);
        point.North.ShouldBeNull();
        point.Azimuth.ShouldBeNull();
        point.Tvd.ShouldBeInRange(1499, 1500);

        // One missing azimuth where the hole is not vertical is enough to lose positions for the whole path.
        Path(S(0, 0), S(1000, 5, 90), S(2000, 5, null)).HasPositions.ShouldBeFalse();
    }

    [Fact]
    public void A_tie_in_carries_position_and_direction()
    {
        var path = Trajectory.Calculate(new[] { S(2100, 10, 180) }, new TieIn(2000, 10, 180, 1990, -100, 5));
        var station = path.Stations.Single();
        Near(station.Tvd, 1990 + 100 * Math.Cos(Math.PI / 18));
        Near(station.North, -100 - 100 * Math.Sin(Math.PI / 18));
        Near(station.East, 5, 1e-6);
        // A station at the tie-in's own depth sits on it; one above it is not part of this path.
        var onIt = Trajectory.Calculate(new[] { S(1500, 3, 90), S(2000, 10, 180), S(2100, 10, 180) }, new TieIn(2000, 10, 180, 1990, -100, 5));
        onIt.Stations.Select(x => x.MeasuredDepth).ShouldBe(new[] { 2000d, 2100d });
        Near(onIt.Stations[0].Tvd, 1990);
        onIt.Stations[0].CourseLength.ShouldBe(0);
    }

    [Fact]
    public void A_point_between_stations_is_on_the_arc()
    {
        var path = Path(QuarterCircle());
        // Halfway round the quarter circle: 45 degrees.
        var point = path.At(1450);
        Near(point.Inclination, 45);
        Near(point.Tvd, 1000 + 572.96 * Math.Sin(Math.PI / 4));
        Near(point.North, 572.96 * (1 - Math.Cos(Math.PI / 4)));
        point.IsProjected.ShouldBeFalse();

        // At a station it is the station.
        var station = path.Stations[5];
        var there = path.At(station.MeasuredDepth);
        Near(there.Tvd, station.Tvd, 1e-9);
        Near(there.North, station.North!.Value, 1e-9);
        Near(there.Inclination, station.Inclination, 1e-9);
    }

    [Fact]
    public void Below_the_last_station_is_projected_straight()
    {
        var path = Path(S(0, 0), S(1000, 60, 90), S(2000, 60, 90));
        var last = path.Stations.Last();
        var below = path.At(2100);
        below.IsProjected.ShouldBeTrue();
        Near(below.Tvd, last.Tvd + 50);
        Near(below.East, last.East!.Value + 86.60);
        Near(below.Inclination, 60);
        path.At(2000).IsProjected.ShouldBeFalse();
        path.At(1999).IsProjected.ShouldBeFalse();
    }

    [Fact]
    public void Sample_includes_every_station_and_no_gap_over_the_step()
    {
        var path = Path(QuarterCircle());
        var points = path.Sample(2000, 50);
        var depths = points.Select(x => x.MeasuredDepth).ToList();
        depths.ShouldBe(depths.OrderBy(x => x).ToList());
        depths.Distinct().Count().ShouldBe(depths.Count);
        foreach (var station in path.Stations)
        {
            depths.ShouldContain(station.MeasuredDepth);
        }

        depths.First().ShouldBe(0);
        depths.Last().ShouldBe(2000);
        depths.Zip(depths.Skip(1), (a, b) => b - a).Max().ShouldBeLessThanOrEqualTo(50);
        points.Where(x => x.MeasuredDepth > 1900).ShouldAllBe(x => x.IsProjected);
        points.Where(x => x.MeasuredDepth <= 1900).ShouldAllBe(x => !x.IsProjected);

        // Asked to stop above the last station, it still carries every station.
        path.Sample(1500, 50).Last().MeasuredDepth.ShouldBe(1900);
    }

    [Fact]
    public void Vertical_section_uses_the_given_azimuth_or_the_last_closure()
    {
        var stations = new[] { S(0, 0), S(1000, 30, 60), S(2000, 30, 60) };
        var given = Trajectory.Calculate(stations, verticalSectionAzimuth: 90);
        given.VerticalSectionAzimuthWasGiven.ShouldBeTrue();
        given.VerticalSectionAzimuth.ShouldBe(90);
        Near(given.Stations.Last().VerticalSection, given.Stations.Last().East!.Value, 1e-9);

        var worked = Trajectory.Calculate(stations);
        worked.VerticalSectionAzimuthWasGiven.ShouldBeFalse();
        var last = worked.Stations.Last();
        Near(worked.VerticalSectionAzimuth, last.ClosureDirection!.Value, 1e-9);
        Near(last.VerticalSection, last.ClosureDistance!.Value, 1e-9);
        Near(last.ClosureDirection, 60, 0.01);

        // West of north comes back as an azimuth, not a negative angle.
        Near(Path(S(0, 0), S(1000, 30, 300), S(2000, 30, 300)).Stations.Last().ClosureDirection, 300, 0.01);
    }

    [Fact]
    public void The_summary_names_kick_off_landing_and_lateral()
    {
        var summary = Path(Horizontal()).Summary!;
        summary.DeepestStation.ShouldBe(13400);
        Near(summary.TvdThere, 7400 + 572.96);
        summary.GreatestInclination.ShouldBe(90);
        summary.GreatestInclinationDepth.ShouldBe(8300);
        Near(summary.GreatestDogleg, 10);
        summary.GreatestDoglegDepth.ShouldBe(7500);
        summary.KicksOffAbout.ShouldBe(7500);
        summary.LandsAbout.ShouldBe(8300);
        summary.LateralLength.ShouldBe(5100);

        var slant = Path(S(0, 0), S(1000, 35, 90), S(4000, 35, 90)).Summary!;
        slant.KicksOffAbout.ShouldBe(1000);
        slant.LandsAbout.ShouldBeNull();
        slant.LateralLength.ShouldBeNull();
        Path(S(0, 0), S(5000, 1)).Summary!.KicksOffAbout.ShouldBeNull();
    }

    [Fact]
    public void Stations_are_taken_in_depth_order_whatever_order_they_arrive_in()
    {
        var ordered = Path(QuarterCircle());
        var shuffled = Path(QuarterCircle().Reverse().ToArray());
        shuffled.Stations.Select(x => x.MeasuredDepth).ShouldBe(ordered.Stations.Select(x => x.MeasuredDepth));
        Near(shuffled.Stations.Last().Tvd, ordered.Stations.Last().Tvd, 1e-9);
    }

    [Fact]
    public void One_station_and_none()
    {
        var one = Path(S(3000, 0));
        one.IsEmpty.ShouldBeFalse();
        Near(one.Stations.Single().Tvd, 3000);
        one.Summary!.DeepestStation.ShouldBe(3000);

        var none = Trajectory.Calculate(new List<StationInput>());
        none.IsEmpty.ShouldBeTrue();
        none.Stations.ShouldBeEmpty();
        none.Summary.ShouldBeNull();
        // Nothing surveyed: straight down from the tie-in, and all of it a projection.
        var point = none.At(1200);
        Near(point.Tvd, 1200);
        point.IsProjected.ShouldBeTrue();
        none.Sample(500, 100).Count.ShouldBe(6);
    }
}
