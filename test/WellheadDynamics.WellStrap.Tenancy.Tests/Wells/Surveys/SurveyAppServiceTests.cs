using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Wells.Surveys;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells.Surveys;

public class SurveyAppServiceTests : SurveyTestBase
{
    private const double Radius = 572.958;

    private IWellDetailAppService Service => GetRequiredService<IWellDetailAppService>();

    private static SaveSurveyDto Dto(Guid wellboreId, SurveyType type = SurveyType.Mwd, bool definitive = true, StationValues[]? stations = null) => new()
    {
        WellboreId = wellboreId, SurveyDate = new DateOnly(2025, 3, 14), Type = type, Company = "Ridgeline Directional",
        AzimuthReference = AzimuthReference.TrueNorth, IsDefinitive = definitive,
        Stations = stations?.Select(ToDto).ToList()
    };

    private static SaveSurveyDto With(SaveSurveyDto dto, Action<SaveSurveyDto> change)
    {
        change(dto);
        return dto;
    }

    private static StationDto ToDto(StationValues x) => new() { MeasuredDepth = x.MeasuredDepth, Inclination = x.Inclination, Azimuth = x.Azimuth };

    [Fact]
    public async Task Surveys_are_added_changed_and_deleted_and_listed_in_the_detail()
    {
        var tenant = await NewTenantAsync("sa-crud");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var id = d.Well.Id;
            (await Service.GetAsync(id)).Wellbores.Single().Surveys.ShouldBeEmpty();

            var detail = await Service.AddSurveyAsync(id, Dto(d.WellboreId, stations: Build()));
            var survey = detail.Wellbores.Single().Surveys.Single();
            (survey.Type, survey.Company, survey.IsDefinitive, survey.StationCount, survey.DeepestStation).ShouldBe(
                (SurveyType.Mwd, "Ridgeline Directional", true, 13, 3000m));
            survey.SurveyDate.ShouldBe(new DateOnly(2025, 3, 14));

            // A header without stations, then its stations.
            detail = await Service.AddSurveyAsync(id, With(Dto(d.WellboreId, SurveyType.Plan, definitive: false), x => x.SurveyDate = new DateOnly(2025, 1, 30)));
            var plan = detail.Wellbores.Single().Surveys.Single(x => x.Type == SurveyType.Plan);
            (plan.StationCount, plan.DeepestStation, plan.IsDefinitive).ShouldBe((0, null, false));
            // Newest first.
            detail.Wellbores.Single().Surveys.Select(x => x.Id).ShouldBe(new[] { survey.Id, plan.Id });
            detail = await Service.SaveSurveyStationsAsync(id, plan.Id, new SaveStationsDto { Stations = Build().Take(5).Select(ToDto).ToList() });
            detail.Wellbores.Single().Surveys.Single(x => x.Id == plan.Id).StationCount.ShouldBe(5);

            detail = await Service.UpdateSurveyAsync(id, plan.Id, With(Dto(d.WellboreId, SurveyType.Gyro, definitive: false), x => { x.Company = "Other Co"; x.VerticalSectionAzimuth = 12; }));
            var changed = detail.Wellbores.Single().Surveys.Single(x => x.Id == plan.Id);
            (changed.Type, changed.Company, changed.VerticalSectionAzimuth, changed.StationCount).ShouldBe((SurveyType.Gyro, "Other Co", 12m, 5));

            detail = await Service.MakeSurveyDefinitiveAsync(id, plan.Id);
            detail.Wellbores.Single().Surveys.Where(x => x.IsDefinitive).Select(x => x.Id).ShouldBe(new[] { plan.Id });
            detail.Wellbores.Single().Path!.SurveyId.ShouldBe(plan.Id);

            detail = await Service.DeleteSurveyAsync(id, plan.Id);
            detail.Wellbores.Single().Surveys.Select(x => x.Id).ShouldBe(new[] { survey.Id });
            detail.Wellbores.Single().Path.ShouldBeNull();
            (await StationRepository.GetCountAsync()).ShouldBe(13);

            // A refusal by a rule comes through with its code, and saves nothing.
            (await Should.ThrowAsync<BusinessException>(() => Service.SaveSurveyStationsAsync(id, survey.Id, new SaveStationsDto
            {
                Stations = new List<StationDto> { new() { MeasuredDepth = 100, Inclination = 5 } }
            }))).Code.ShouldBe("WellStrap:Surveys:AzimuthRequired");
            (await StationRepository.GetCountAsync()).ShouldBe(13);
        });
    }

    [Fact]
    public async Task Changing_needs_edit_deleting_needs_delete_and_a_survey_of_another_well_is_not_found()
    {
        var tenant = await NewTenantAsync("sa-perm");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var id = d.Well.Id;
            var survey = (await Service.AddSurveyAsync(id, Dto(d.WellboreId, stations: Build()))).Wellbores.Single().Surveys.Single();
            var (other, _) = await AddWellAsync(d.Basics, "77");

            using (Permissions.Deny(WellStrapPermissions.Wells.Edit))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Service.AddSurveyAsync(id, Dto(d.WellboreId)));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Service.UpdateSurveyAsync(id, survey.Id, Dto(d.WellboreId)));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Service.SaveSurveyStationsAsync(id, survey.Id, new SaveStationsDto()));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Service.MakeSurveyDefinitiveAsync(id, survey.Id));
                (await Service.GetSurveyAsync(id, survey.Id)).Stations.Count.ShouldBe(13);
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Delete))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Service.DeleteSurveyAsync(id, survey.Id));
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Service.GetSurveyAsync(id, survey.Id));
            }

            // Through another well, the survey is not there.
            await Should.ThrowAsync<EntityNotFoundException>(() => Service.GetSurveyAsync(other.Id, survey.Id));
            await Should.ThrowAsync<EntityNotFoundException>(() => Service.DeleteSurveyAsync(other.Id, survey.Id));
            await Should.ThrowAsync<EntityNotFoundException>(() => Service.SaveSurveyStationsAsync(other.Id, survey.Id, new SaveStationsDto()));
            await Should.ThrowAsync<EntityNotFoundException>(() => Service.MakeSurveyDefinitiveAsync(other.Id, survey.Id));
            await Should.ThrowAsync<EntityNotFoundException>(() => Service.UpdateSurveyAsync(other.Id, survey.Id, Dto(other.Wellbores.First().Id)));
            (await SurveyRepository.GetCountAsync()).ShouldBe(1);
        });
    }

    [Fact]
    public async Task One_survey_is_read_with_what_was_worked_out_for_it()
    {
        var tenant = await NewTenantAsync("sa-get");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var id = d.Well.Id;
            d.Well.GetWellbore(d.WellboreId).SetDepths(3200, null);
            await WellRepository.UpdateAsync(d.Well, autoSave: true);
            var survey = (await Service.AddSurveyAsync(id, Dto(d.WellboreId, stations: Build()))).Wellbores.Single().Surveys.Single();
            var planned = Build().Select(x => x with { Azimuth = x.Inclination == 0 ? 0 : 5 }).ToArray();
            var plan = (await Service.AddSurveyAsync(id, Dto(d.WellboreId, SurveyType.Plan, false, planned))).Wellbores.Single().Surveys
                .Single(x => x.Type == SurveyType.Plan);

            var read = await Service.GetSurveyAsync(id, survey.Id);
            read.Survey.Id.ShouldBe(survey.Id);
            read.HasPositions.ShouldBeTrue();
            read.VerticalSectionAzimuthWasGiven.ShouldBeFalse();
            read.VerticalSectionAzimuth.ShouldBe(0, 0.01);
            read.Stations.Count.ShouldBe(13);
            var expected = Trajectory.Calculate(Build().Select(x => new StationInput((double)x.MeasuredDepth, (double)x.Inclination, (double?)x.Azimuth)).ToList());
            for (var i = 0; i < 13; i++)
            {
                var (got, want) = (read.Stations[i], expected.Stations[i]);
                got.MeasuredDepth.ShouldBe(want.MeasuredDepth);
                got.Tvd.ShouldBe(want.Tvd, 0.006);
                got.North!.Value.ShouldBe(want.North!.Value, 0.006);
                got.DoglegSeverity!.Value.ShouldBe(want.DoglegSeverity!.Value, 0.006);
                got.VerticalSection!.Value.ShouldBe(want.VerticalSection!.Value, 0.006);
            }

            read.Summary!.LandsAbout.ShouldBe(1900);
            read.Summary.LateralLength.ShouldBe(1100);
            read.Summary.TvdThere.ShouldBe(1000 + Radius, 0.01);
            // Points to draw: to total depth, the part below the last station flagged.
            read.Points.Last().MeasuredDepth.ShouldBe(3200);
            read.Points.Last().IsProjected.ShouldBeTrue();
            read.Points.Single(x => x.MeasuredDepth == 3000).IsProjected.ShouldBeFalse();
            // The wellbore's plan comes along for comparison, drawn on this survey's section.
            read.PlanPoints.ShouldNotBeNull();
            read.PlanPoints!.Last().East!.Value.ShouldBeGreaterThan(50);
            read.ParentPoints.ShouldBeNull();

            // Read for itself, the plan has no plan beside it.
            (await Service.GetSurveyAsync(id, plan.Id)).PlanPoints.ShouldBeNull();

            // A given vertical-section azimuth is used and said to be given.
            await Service.UpdateSurveyAsync(id, survey.Id, With(Dto(d.WellboreId), x => x.VerticalSectionAzimuth = 90));
            read = await Service.GetSurveyAsync(id, survey.Id);
            read.VerticalSectionAzimuthWasGiven.ShouldBeTrue();
            read.Stations.Last().VerticalSection!.Value.ShouldBe(0, 0.01);
        });
    }

    [Fact]
    public async Task An_inclination_only_survey_gives_depths_and_no_positions()
    {
        var tenant = await NewTenantAsync("sa-inc");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var id = d.Well.Id;
            var stations = new[] { St(0, 0, null), St(4000, 2, null), St(8000, 3, null) };
            var detail = await Service.AddSurveyAsync(id, Dto(d.WellboreId, SurveyType.InclinationOnly, true, stations));
            var path = detail.Wellbores.Single().Path!;
            path.HasPositions.ShouldBeFalse();
            path.FromInclinationOnly.ShouldBeTrue();
            path.Points.ShouldAllBe(x => x.North == null && x.East == null && x.VerticalSection == null);
            path.Points.Last().Tvd.ShouldBeInRange(7990, 7999.9);

            var read = await Service.GetSurveyAsync(id, detail.Wellbores.Single().Surveys.Single().Id);
            read.HasPositions.ShouldBeFalse();
            read.Stations.ShouldAllBe(x => x.North == null && x.DoglegSeverity == null);
            read.Stations.Last().Tvd.ShouldBeInRange(7990, 7999.9);
        });
    }

    [Fact]
    public async Task The_detail_carries_the_path_and_true_vertical_depths_only_where_there_is_a_definitive_survey()
    {
        var tenant = await NewTenantAsync("sa-tvd");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var id = d.Well.Id;
            d.Well.GetWellbore(d.WellboreId).SetDepths(3200, null);
            await WellRepository.UpdateAsync(d.Well, autoSave: true);
            await Service.AddPerforationAsync(id, new SavePerforationDto { CompletionId = d.CompletionId, Top = 1450, Bottom = 1900 });
            await Service.AddPerforationAsync(id, new SavePerforationDto { CompletionId = d.CompletionId, Top = 2900, Bottom = 3100 });
            await Service.AddFormationTopAsync(id, new SaveFormationTopDto { WellboreId = d.WellboreId, FormationId = d.FormationId, Top = 1450 });
            await Service.AddPlugAsync(id, new SavePlugDto { WellboreId = d.WellboreId, PlugTypeId = d.BridgePlug, Top = 3150 });

            // Without a survey nothing is added.
            var before = (await Service.GetAsync(id)).Wellbores.Single();
            before.Path.ShouldBeNull();
            before.TotalDepthTvd.ShouldBeNull();
            before.Completions.Single().Perforations.ShouldAllBe(x => x.TopTvd == null && x.BottomTvd == null && !x.TvdIsProjected);
            before.FormationTops.Single().TopTvd.ShouldBeNull();
            before.Plugs.Single().TopTvd.ShouldBeNull();

            // A plan is not a path.
            (await Service.AddSurveyAsync(id, Dto(d.WellboreId, SurveyType.Plan, false, Build()))).Wellbores.Single().Path.ShouldBeNull();

            var bore = (await Service.AddSurveyAsync(id, Dto(d.WellboreId, stations: Build()))).Wellbores.Single();
            var path = bore.Path!;
            (path.HasPositions, path.FromInclinationOnly, path.TiedInAtSurface, path.LastStationDepth).ShouldBe((true, false, false, 3000d));
            path.Summary.LandsAbout.ShouldBe(1900);
            path.Points.First().MeasuredDepth.ShouldBe(0);
            path.Points.Last().MeasuredDepth.ShouldBe(3200);
            path.Points.Zip(path.Points.Skip(1), (a, b) => b.MeasuredDepth - a.MeasuredDepth).Max().ShouldBeLessThanOrEqualTo(50);

            var halfway = 1000 + Radius * Math.Sin(Math.PI / 4);
            var perforations = bore.Completions.Single().Perforations;
            perforations[0].TopTvd!.Value.ShouldBe(halfway, 0.01);
            perforations[0].BottomTvd!.Value.ShouldBe(1000 + Radius, 0.01);
            perforations[0].TvdIsProjected.ShouldBeFalse();
            // The second reaches below the last station: its bottom is a projection.
            perforations[1].BottomTvd!.Value.ShouldBe(1000 + Radius, 0.01);
            perforations[1].TvdIsProjected.ShouldBeTrue();
            bore.FormationTops.Single().TopTvd!.Value.ShouldBe(halfway, 0.01);
            bore.FormationTops.Single().BottomTvd.ShouldBeNull();
            bore.Plugs.Single().TvdIsProjected.ShouldBeTrue();
            bore.TotalDepthTvd!.Value.ShouldBe(1000 + Radius, 0.01);
            bore.TotalDepthTvdIsProjected.ShouldBeTrue();

            // The other wellbore of the same well has no survey and gains nothing.
            var sidetrack = await AddSidetrackAsync(d.Well, d.WellboreId, null);
            var both = await Service.GetAsync(id);
            both.Wellbores.Single(x => x.Id == sidetrack.Id).Path.ShouldBeNull();
            both.Wellbores.Single(x => x.Id == d.WellboreId).Path.ShouldNotBeNull();
        });
    }

    [Fact]
    public async Task A_survey_of_one_station_or_none_is_read_without_failing()
    {
        var tenant = await NewTenantAsync("sa-thin");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var id = d.Well.Id;
            d.Well.GetWellbore(d.WellboreId).SetDepths(3200, null);
            await WellRepository.UpdateAsync(d.Well, autoSave: true);
            await Service.AddPerforationAsync(id, new SavePerforationDto { CompletionId = d.CompletionId, Top = 1450, Bottom = 1900 });

            // Definitive, and nothing entered yet: no path, and the survey itself still opens.
            var empty = (await Service.AddSurveyAsync(id, Dto(d.WellboreId))).Wellbores.Single();
            empty.Path.ShouldBeNull();
            var surveyId = empty.Surveys.Single().Id;
            var opened = await Service.GetSurveyAsync(id, surveyId);
            opened.Stations.ShouldBeEmpty();
            opened.Summary.ShouldBeNull();

            // One station at surface: everything below it is a projection straight down.
            var atSurface = (await Service.SaveSurveyStationsAsync(id, surveyId, new SaveStationsDto { Stations = new List<StationDto> { new() { MeasuredDepth = 0, Inclination = 0 } } }))
                .Wellbores.Single();
            atSurface.TotalDepthTvd.ShouldBe(3200);
            atSurface.TotalDepthTvdIsProjected.ShouldBeTrue();
            atSurface.Completions.Single().Perforations.Single().TopTvd.ShouldBe(1450);
            atSurface.Path!.Points.Last().MeasuredDepth.ShouldBe(3200);
            (await Service.GetSurveyAsync(id, surveyId)).Stations.Count.ShouldBe(1);

            // One station part-way down, off vertical: tied in from surface above it, projected below.
            var partWay = (await Service.SaveSurveyStationsAsync(id, surveyId, new SaveStationsDto { Stations = new List<StationDto> { new() { MeasuredDepth = 1000, Inclination = 30, Azimuth = 90 } } }))
                .Wellbores.Single();
            partWay.TotalDepthTvd!.Value.ShouldBeLessThan(3200);
            partWay.Path!.Points.ShouldAllBe(x => !double.IsNaN(x.Tvd));
            (await Service.GetSurveyAsync(id, surveyId)).Summary.ShouldNotBeNull();
        });
    }

    [Fact]
    public async Task A_sidetrack_is_read_on_its_parent_and_the_well_is_warned_when_it_cannot_be()
    {
        var tenant = await NewTenantAsync("sa-side");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var id = d.Well.Id;
            d.Well.GetWellbore(d.WellboreId).SetDepths(2000, null);
            await WellRepository.UpdateAsync(d.Well, autoSave: true);
            await Service.AddSurveyAsync(id, Dto(d.WellboreId, stations: Build()));
            var sidetrack = await AddSidetrackAsync(d.Well, d.WellboreId, 1450);
            var detail = await Service.AddSurveyAsync(id, Dto(sidetrack.Id, stations: new[] { St(1550, 45, 0), St(1650, 45, 20) }));

            var bore = detail.Wellbores.Single(x => x.Id == sidetrack.Id);
            bore.Path!.TiedInAtSurface.ShouldBeFalse();
            bore.Path.Points.First().MeasuredDepth.ShouldBe(0);
            var read = await Service.GetSurveyAsync(id, bore.Surveys.Single().Id);
            read.Stations.Select(x => x.MeasuredDepth).ShouldBe(new[] { 1550d, 1650d });
            read.ParentPoints.ShouldNotBeNull();
            read.ParentPoints!.Last().MeasuredDepth.ShouldBe(3000);

            // The original hole's survey runs past its total depth of 2,000 ft.
            detail.Warnings.Single().Kind.ShouldBe((int)WellCheckKind.StationBelowTotalDepth);
            detail.Warnings.Single().Tab.ShouldBe("surveys");
            detail.Warnings.Single().WellboreId.ShouldBe(d.WellboreId);

            // Without a kick-off point the sidetrack cannot be placed, and the well says so.
            sidetrack.KickOffPoint = null;
            await WellRepository.UpdateAsync(d.Well, autoSave: true);
            detail = await Service.GetAsync(id);
            detail.Wellbores.Single(x => x.Id == sidetrack.Id).Path!.TiedInAtSurface.ShouldBeTrue();
            detail.Warnings.Select(x => x.Kind).OrderBy(x => x).ShouldBe(
                new[] { (int)WellCheckKind.StationBelowTotalDepth, (int)WellCheckKind.SidetrackTiedInAtSurface });
        });
    }
}
