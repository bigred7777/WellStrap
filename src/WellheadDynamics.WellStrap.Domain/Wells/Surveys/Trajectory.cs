using System;
using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.Wells.Surveys;

/// <summary>A survey station as entered: depth along the hole, angle from vertical, and compass direction if it was measured.</summary>
public record StationInput(double MeasuredDepth, double Inclination, double? Azimuth);

/// <summary>Where a path starts: a depth, the direction of the hole there, and the position already reached.</summary>
public record TieIn(double MeasuredDepth, double Inclination, double Azimuth, double Tvd, double North, double East)
{
    /// <summary>The wellhead: depth zero, pointing straight down.</summary>
    public static TieIn Surface { get; } = new(0, 0, 0, 0, 0, 0);
}

/// <summary>A station with what was worked out for it. The position fields are empty when the survey has no usable azimuths.</summary>
public record PathStation(
    double MeasuredDepth, double Inclination, double? Azimuth, double CourseLength, double Tvd, double? North, double? East,
    double? VerticalSection, double? ClosureDistance, double? ClosureDirection, double? DoglegSeverity);

/// <summary>A position on the path at some depth. Projected means below the last station, on its direction held straight.</summary>
public record PathPoint(
    double MeasuredDepth, double Tvd, double? North, double? East, double? VerticalSection, double Inclination, double? Azimuth, bool IsProjected);

/// <summary>A path in a few figures. "About" depths are the first stations past 3 and 85 degrees.</summary>
public record PathSummary(
    double DeepestStation, double TvdThere, double GreatestInclination, double GreatestInclinationDepth, double? GreatestDogleg,
    double? GreatestDoglegDepth, double? KicksOffAbout, double? LandsAbout, double? LateralLength);

/// <summary>
/// The path of a wellbore worked out from its survey stations by minimum curvature: between two
/// stations the hole is taken to be an arc of a circle that leaves the upper one and arrives at the
/// lower one in their measured directions. Depths are feet, angles degrees, dogleg severity degrees
/// per 100 ft. Nothing here is stored: the path is worked out from the stations whenever it is wanted.
///
/// A survey with a station that is off vertical and has no azimuth cannot be placed on a map. Its
/// true vertical depths are still worked out, as for a hole that never turns, and its north, east,
/// closure, vertical section and dogleg are left empty.
/// </summary>
public class Trajectory
{
    public const double KickOffInclination = 3;
    public const double LandingInclination = 85;
    private const double Tiny = 1e-7;

    private readonly record struct Vector(double N, double E, double D)
    {
        public static Vector Of(double inclination, double azimuth)
        {
            var (i, a) = (Radians(inclination), Radians(azimuth));
            return new Vector(Math.Sin(i) * Math.Cos(a), Math.Sin(i) * Math.Sin(a), Math.Cos(i));
        }

        public double Inclination => Degrees(Math.Acos(Math.Clamp(D, -1, 1)));

        /// <summary>The compass direction; where the hole is vertical there is none, and the one given is kept.</summary>
        public double Azimuth(double whenVertical) =>
            Math.Sqrt(N * N + E * E) < Tiny ? whenVertical : Compass(Degrees(Math.Atan2(E, N)));
    }

    private sealed record Node(double Depth, Vector Direction, double Azimuth, double Tvd, double North, double East);

    private readonly List<Node> _nodes = new();
    private readonly TieIn _tieIn;

    public IReadOnlyList<PathStation> Stations { get; }
    public PathSummary? Summary { get; }

    /// <summary>False when a station off vertical has no azimuth: depths are worked out, positions are not.</summary>
    public bool HasPositions { get; }

    public double VerticalSectionAzimuth { get; }
    public bool VerticalSectionAzimuthWasGiven { get; }
    public bool IsEmpty => Stations.Count == 0;

    private Trajectory(IReadOnlyList<StationInput> stations, TieIn tieIn, double? verticalSectionAzimuth)
    {
        _tieIn = tieIn;
        // Stations above the tie-in belong to whatever the path is tied in to.
        var ordered = stations.Where(x => x.MeasuredDepth >= tieIn.MeasuredDepth).OrderBy(x => x.MeasuredDepth).ToList();
        HasPositions = ordered.All(x => x.Azimuth != null || x.Inclination == 0);

        var start = new Node(
            tieIn.MeasuredDepth, Vector.Of(tieIn.Inclination, tieIn.Azimuth), Compass(tieIn.Azimuth), tieIn.Tvd, tieIn.North, tieIn.East);
        _nodes.Add(start);
        var doglegs = new List<double> { 0 };
        var previous = start;
        foreach (var station in ordered)
        {
            // A vertical station has no direction of its own; it keeps the one above so that a later turn is measured from it.
            var azimuth = HasPositions ? Compass(station.Azimuth ?? previous.Azimuth) : 0;
            var direction = Vector.Of(station.Inclination, azimuth);
            var course = station.MeasuredDepth - previous.Depth;
            var dogleg = Dogleg(previous.Direction, direction);
            var factor = Ratio(dogleg);
            var node = new Node(
                station.MeasuredDepth, direction, azimuth,
                previous.Tvd + course / 2 * (previous.Direction.D + direction.D) * factor,
                previous.North + course / 2 * (previous.Direction.N + direction.N) * factor,
                previous.East + course / 2 * (previous.Direction.E + direction.E) * factor);
            if (course == 0 && ReferenceEquals(previous, start))
            {
                // A station at the tie-in's own depth sits on it.
                _nodes[0] = node;
                doglegs[0] = 0;
            }
            else
            {
                _nodes.Add(node);
                doglegs.Add(dogleg);
            }

            previous = node;
        }

        var last = _nodes[^1];
        VerticalSectionAzimuthWasGiven = verticalSectionAzimuth != null;
        VerticalSectionAzimuth = verticalSectionAzimuth != null ? Compass(verticalSectionAzimuth.Value) : Direction(last.North, last.East);

        // The first node is the tie-in itself unless a station sat on it.
        var firstStation = ordered.Count > 0 && ordered[0].MeasuredDepth == tieIn.MeasuredDepth ? 0 : 1;
        var result = new List<PathStation>();
        for (var i = firstStation; i < _nodes.Count; i++)
        {
            var node = _nodes[i];
            var input = ordered[i - firstStation];
            var course = i == 0 ? 0 : node.Depth - _nodes[i - 1].Depth;
            result.Add(new PathStation(
                node.Depth, input.Inclination, input.Azimuth, course, node.Tvd,
                HasPositions ? node.North : null,
                HasPositions ? node.East : null,
                HasPositions ? Section(node.North, node.East) : null,
                HasPositions ? Math.Sqrt(node.North * node.North + node.East * node.East) : null,
                HasPositions ? Direction(node.North, node.East) : null,
                HasPositions ? (course > 0 ? Degrees(doglegs[i]) * 100 / course : 0) : null));
        }

        Stations = result;
        Summary = Summarise(result);
    }

    /// <summary>The path of the stations, starting from the tie-in, or from the wellhead when none is given.</summary>
    public static Trajectory Calculate(IReadOnlyList<StationInput> stations, TieIn? tieIn = null, double? verticalSectionAzimuth = null) =>
        new(stations, tieIn ?? TieIn.Surface, verticalSectionAzimuth);

    /// <summary>
    /// The position at a depth: on the arc between the stations around it; below the last station, on its
    /// direction held straight and flagged as projected; above the tie-in, at the tie-in.
    /// </summary>
    public PathPoint At(double measuredDepth)
    {
        var last = _nodes[^1];
        if (measuredDepth >= last.Depth)
        {
            var beyond = measuredDepth - last.Depth;
            return Point(
                measuredDepth, last.Direction, last.Azimuth, last.Tvd + beyond * last.Direction.D, last.North + beyond * last.Direction.N,
                last.East + beyond * last.Direction.E, beyond > 0 || IsEmpty);
        }

        if (measuredDepth <= _nodes[0].Depth)
        {
            var first = _nodes[0];
            return Point(first.Depth, first.Direction, first.Azimuth, first.Tvd, first.North, first.East, false);
        }

        var lower = _nodes.FindIndex(x => x.Depth >= measuredDepth);
        var (a, b) = (_nodes[lower - 1], _nodes[lower]);
        var course = b.Depth - a.Depth;
        var fraction = (measuredDepth - a.Depth) / course;
        var dogleg = Dogleg(a.Direction, b.Direction);

        // The direction part-way round the arc: the upper direction turned toward the lower by that share of the dogleg.
        Vector direction;
        if (dogleg < Tiny)
        {
            direction = a.Direction;
        }
        else
        {
            var (wa, wb) = (Math.Sin((1 - fraction) * dogleg) / Math.Sin(dogleg), Math.Sin(fraction * dogleg) / Math.Sin(dogleg));
            direction = new Vector(
                wa * a.Direction.N + wb * b.Direction.N, wa * a.Direction.E + wb * b.Direction.E, wa * a.Direction.D + wb * b.Direction.D);
        }

        var factor = Ratio(fraction * dogleg);
        var half = course * fraction / 2;
        return Point(
            measuredDepth, direction, direction.Azimuth(a.Azimuth),
            a.Tvd + half * (a.Direction.D + direction.D) * factor,
            a.North + half * (a.Direction.N + direction.N) * factor,
            a.East + half * (a.Direction.E + direction.E) * factor, false);
    }

    /// <summary>
    /// Points down the path for drawing: one at every station, and others so that no two are further apart
    /// than the step, from the start to the depth asked for or the last station, whichever is deeper.
    /// </summary>
    public IReadOnlyList<PathPoint> Sample(double toDepth, double step = 50)
    {
        var end = Math.Max(toDepth, _nodes[^1].Depth);
        var depths = new SortedSet<double>(_nodes.Select(x => x.Depth)) { end };
        var marks = depths.ToList();
        for (var i = 1; i < marks.Count; i++)
        {
            var pieces = (int)Math.Ceiling((marks[i] - marks[i - 1]) / step - 1e-9);
            for (var k = 1; k < pieces; k++)
            {
                depths.Add(marks[i - 1] + (marks[i] - marks[i - 1]) * k / pieces);
            }
        }

        return depths.Select(At).ToList();
    }

    private PathPoint Point(double depth, Vector direction, double azimuth, double tvd, double north, double east, bool projected) => new(
        depth, tvd,
        HasPositions ? north : null,
        HasPositions ? east : null,
        HasPositions ? Section(north, east) : null,
        direction.Inclination,
        HasPositions ? azimuth : null,
        projected);

    private double Section(double north, double east) =>
        north * Math.Cos(Radians(VerticalSectionAzimuth)) + east * Math.Sin(Radians(VerticalSectionAzimuth));

    private PathSummary? Summarise(IReadOnlyList<PathStation> stations)
    {
        if (stations.Count == 0)
        {
            return null;
        }

        var last = stations[^1];
        // Of equals, the shallowest is named: a steady build has the same dogleg all the way.
        var steepest = stations.Aggregate((best, x) => x.Inclination > best.Inclination ? x : best);
        var sharpest = HasPositions ? stations.Aggregate((best, x) => x.DoglegSeverity > best.DoglegSeverity + 1e-9 ? x : best) : null;
        var kickOff = stations.FirstOrDefault(x => x.Inclination > KickOffInclination)?.MeasuredDepth;
        var landing = stations.FirstOrDefault(x => x.Inclination >= LandingInclination)?.MeasuredDepth;
        return new PathSummary(
            last.MeasuredDepth, last.Tvd, steepest.Inclination, steepest.MeasuredDepth, sharpest?.DoglegSeverity, sharpest?.MeasuredDepth,
            kickOff, landing, landing == null ? null : last.MeasuredDepth - landing);
    }

    /// <summary>The angle between two directions of the hole, in radians.</summary>
    private static double Dogleg(Vector a, Vector b) => Math.Acos(Math.Clamp(a.N * b.N + a.E * b.E + a.D * b.D, -1, 1));

    /// <summary>How much longer the arc's chord sum is than a straight average; 1 when the hole does not bend.</summary>
    private static double Ratio(double dogleg) => dogleg < Tiny ? 1 : 2 / dogleg * Math.Tan(dogleg / 2);

    private static double Direction(double north, double east) =>
        Math.Sqrt(north * north + east * east) < Tiny ? 0 : Compass(Degrees(Math.Atan2(east, north)));

    private static double Compass(double degrees)
    {
        var turned = degrees % 360;
        return turned < 0 ? turned + 360 : turned;
    }

    private static double Radians(double degrees) => degrees * Math.PI / 180;

    private static double Degrees(double radians) => radians * 180 / Math.PI;
}
