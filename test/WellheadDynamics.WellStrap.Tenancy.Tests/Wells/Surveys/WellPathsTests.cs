using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Wells.Surveys;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells.Surveys;

public class WellPathsTests : SurveyTestBase
{
    private const double Radius = 572.958;

    [Fact]
    public async Task A_wellbore_has_a_path_only_with_a_definitive_survey()
    {
        var tenant = await NewTenantAsync("wp-def");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            (await Paths.OfWellboreAsync(d.Well, d.WellboreId)).ShouldBeNull();
            var plan = await AddSurveyAsync(d.Well, d.WellboreId, Build(), SurveyType.Plan, definitive: false);
            var gyro = await AddSurveyAsync(d.Well, d.WellboreId, new[] { St(0, 0), St(500, 0) }, SurveyType.Gyro, definitive: false);
            (await Paths.OfWellboreAsync(d.Well, d.WellboreId)).ShouldBeNull();

            await Surveys.MakeDefinitiveAsync(gyro);
            var path = (await Paths.OfWellboreAsync(d.Well, d.WellboreId))!;
            path.Trajectory.Stations.Count.ShouldBe(2);
            path.SurveyId.ShouldBe(gyro.Id);
            path.TiedInAtSurface.ShouldBeFalse();

            // Any survey can be worked out for itself, definitive or not.
            var planned = await Paths.OfSurveyAsync(d.Well, plan);
            planned.Trajectory.Stations.Last().Tvd.ShouldBe(1000 + Radius, 0.01);
            planned.Trajectory.Stations.Last().North!.Value.ShouldBe(Radius + 1100, 0.01);
        });
    }

    [Fact]
    public async Task A_sidetrack_starts_on_its_parent_at_the_kick_off_point()
    {
        var tenant = await NewTenantAsync("wp-side");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await AddSurveyAsync(d.Well, d.WellboreId, Build());
            // Kicked off at 1450 ft, where the parent is at 45 degrees heading north; the sidetrack holds that and turns east.
            var sidetrack = await AddSidetrackAsync(d.Well, d.WellboreId, 1450);
            var survey = await AddSurveyAsync(d.Well, sidetrack.Id, new[] { St(1550, 45, 0), St(1650, 45, 20) });

            var path = (await Paths.OfWellboreAsync(d.Well, sidetrack.Id))!;
            path.TiedInAtSurface.ShouldBeFalse();
            var parent = (await Paths.OfWellboreAsync(d.Well, d.WellboreId))!.Trajectory;
            var at = parent.At(1450);
            // Above and at the kick-off point, the sidetrack is the parent.
            path.Trajectory.At(1200).Tvd.ShouldBe(parent.At(1200).Tvd, 1e-6);
            path.Trajectory.At(1450).North!.Value.ShouldBe(at.North!.Value, 1e-6);
            // Its first station is 100 ft further on at 45 degrees, straight.
            var first = path.Trajectory.At(1550);
            first.Tvd.ShouldBe(at.Tvd + 100 * Math.Cos(Math.PI / 4), 0.01);
            first.North!.Value.ShouldBe(at.North!.Value + 100 * Math.Sin(Math.PI / 4), 0.01);
            // Below it the two differ: the parent kept building.
            path.Trajectory.At(1650).Tvd.ShouldBeGreaterThan(parent.At(1650).Tvd + 10);
            path.Trajectory.At(1650).East!.Value.ShouldBeGreaterThan(5);

            // Its own survey lists only its own stations, placed by the same path.
            var own = await Paths.OfSurveyAsync(d.Well, survey);
            own.OwnStations.Select(x => x.MeasuredDepth).ShouldBe(new[] { 1550d, 1650d });
            own.OwnStations[0].Tvd.ShouldBe(first.Tvd, 1e-6);

            // Stations of the sidetrack's survey above its kick-off point are the parent's hole, and are not used.
            await Surveys.SetStationsAsync(survey, new[] { St(1000, 3, 90), St(1550, 45, 0), St(1650, 45, 20) });
            (await Paths.OfWellboreAsync(d.Well, sidetrack.Id))!.Trajectory.At(1550).Tvd.ShouldBe(first.Tvd, 1e-6);
        });
    }

    [Fact]
    public async Task A_sidetrack_that_cannot_be_tied_in_starts_at_surface_and_says_so()
    {
        var tenant = await NewTenantAsync("wp-surface");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var stations = new[] { St(1550, 45, 0), St(1650, 45, 0) };

            // No kick-off point.
            var noDepth = await AddSidetrackAsync(d.Well, d.WellboreId, null);
            await AddSurveyAsync(d.Well, noDepth.Id, stations);
            (await Paths.OfWellboreAsync(d.Well, noDepth.Id))!.TiedInAtSurface.ShouldBeTrue();

            // A kick-off point, but the parent has no survey.
            var noParentPath = await AddSidetrackAsync(d.Well, d.WellboreId, 1450);
            await AddSurveyAsync(d.Well, noParentPath.Id, stations);
            var path = (await Paths.OfWellboreAsync(d.Well, noParentPath.Id))!;
            path.TiedInAtSurface.ShouldBeTrue();
            path.Trajectory.Stations.First().CourseLength.ShouldBe(1550);

            // The parent's survey measures no direction: it cannot place the sidetrack either.
            await AddSurveyAsync(d.Well, d.WellboreId, new[] { St(0, 0, null), St(2000, 2, null) }, SurveyType.InclinationOnly);
            (await Paths.OfWellboreAsync(d.Well, noParentPath.Id))!.TiedInAtSurface.ShouldBeTrue();

            // The original hole is not a sidetrack and has nothing to say about it.
            (await Paths.OfWellboreAsync(d.Well, d.WellboreId))!.TiedInAtSurface.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task A_kick_off_point_below_the_parents_last_station_ties_in_on_its_projection()
    {
        var tenant = await NewTenantAsync("wp-below");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await AddSurveyAsync(d.Well, d.WellboreId, new[] { St(0, 0), St(1000, 0) });
            var sidetrack = await AddSidetrackAsync(d.Well, d.WellboreId, 1500);
            await AddSurveyAsync(d.Well, sidetrack.Id, new[] { St(1600, 10, 90) });

            var path = (await Paths.OfWellboreAsync(d.Well, sidetrack.Id))!;
            path.TiedInAtSurface.ShouldBeFalse();
            path.Trajectory.At(1500).Tvd.ShouldBe(1500, 1e-6);
            path.Trajectory.At(1600).Tvd.ShouldBeInRange(1599, 1600);
        });
    }
}
