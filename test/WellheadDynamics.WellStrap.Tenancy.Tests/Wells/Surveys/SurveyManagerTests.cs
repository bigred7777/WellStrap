using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Wells.Surveys;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells.Surveys;

public class SurveyManagerTests : SurveyTestBase
{
    private static async Task ShouldRefuseAsync(Func<Task> action, string rule) =>
        (await Should.ThrowAsync<BusinessException>(action)).Code.ShouldBe($"WellStrap:Surveys:{rule}");

    [Fact]
    public async Task Stations_must_be_in_range_and_no_two_at_one_depth()
    {
        var tenant = await NewTenantAsync("sv-rules");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var survey = await Surveys.CreateAsync(d.Well, d.WellboreId, Header(), true);
            Task Set(params StationValues[] stations) => Surveys.SetStationsAsync(survey, stations);

            await ShouldRefuseAsync(() => Set(St(-1, 0)), "DepthOutOfRange");
            await ShouldRefuseAsync(() => Set(St(100000, 0)), "DepthOutOfRange");
            await ShouldRefuseAsync(() => Set(St(100, -0.1m)), "InclinationOutOfRange");
            await ShouldRefuseAsync(() => Set(St(100, 180.01m)), "InclinationOutOfRange");
            await ShouldRefuseAsync(() => Set(St(100, 5, 360.01m)), "AzimuthOutOfRange");
            await ShouldRefuseAsync(() => Set(St(100, 5, -1)), "AzimuthOutOfRange");
            await ShouldRefuseAsync(() => Set(St(100, 5, 10), St(200, 6, 10), St(100, 7, 10)), "DuplicateDepth");
            // Off vertical, a station of a survey that measures direction must say which way.
            await ShouldRefuseAsync(() => Set(St(0, 0, null), St(100, 5, null)), "AzimuthRequired");
            (await StationRepository.GetCountAsync()).ShouldBe(0);

            // Vertical needs no direction; 360 is north and is kept as 0; 180 degrees of inclination is allowed.
            await Set(St(200, 4, 360), St(0, 0, null), St(100, 0, null), St(300, 180, 12.5m));
            var saved = (await StationRepository.GetListAsync(x => x.SurveyId == survey.Id)).OrderBy(x => x.MeasuredDepth).ToList();
            saved.Select(x => (x.MeasuredDepth, x.Inclination, x.Azimuth)).ShouldBe(new (decimal, decimal, decimal?)[]
            {
                (0, 0, null), (100, 0, null), (200, 4, 0), (300, 180, 12.5m)
            });
        });
    }

    [Fact]
    public async Task An_inclination_only_survey_takes_no_azimuths()
    {
        var tenant = await NewTenantAsync("sv-inc");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var survey = await Surveys.CreateAsync(d.Well, d.WellboreId, Header(SurveyType.InclinationOnly), true);
            await ShouldRefuseAsync(() => Surveys.SetStationsAsync(survey, new[] { St(500, 1, 90) }), "AzimuthNotAllowed");
            await Surveys.SetStationsAsync(survey, new[] { St(500, 1, null), St(1000, 2.5m, null) });

            // Its type cannot be changed to one that needs azimuths while its stations have none, nor the other way about.
            await ShouldRefuseAsync(() => Surveys.UpdateAsync(survey, Header(SurveyType.Gyro)), "AzimuthRequired");
            var gyro = await AddSurveyAsync(d.Well, d.WellboreId, Build(), SurveyType.Gyro, definitive: false);
            await ShouldRefuseAsync(() => Surveys.UpdateAsync(gyro, Header(SurveyType.InclinationOnly)), "AzimuthNotAllowed");
            await Surveys.UpdateAsync(gyro, Header(SurveyType.Other, 15) with { Company = "Other Co", Comments = "rerun" });
            var read = await SurveyRepository.GetAsync(gyro.Id);
            (read.Type, read.Company, read.VerticalSectionAzimuth, read.Comments).ShouldBe((SurveyType.Other, "Other Co", 15m, "rerun"));
            await ShouldRefuseAsync(() => Surveys.UpdateAsync(gyro, Header(SurveyType.Mwd, 360.5m)), "AzimuthOutOfRange");
        });
    }

    [Fact]
    public async Task Stations_are_replaced_as_a_set()
    {
        var tenant = await NewTenantAsync("sv-set");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var survey = await AddSurveyAsync(d.Well, d.WellboreId, Build());
            (await StationRepository.GetListAsync(x => x.SurveyId == survey.Id)).Count.ShouldBe(13);

            await Surveys.SetStationsAsync(survey, new[] { St(0, 0), St(1000, 0), St(1100, 12) });
            var left = (await StationRepository.GetListAsync(x => x.SurveyId == survey.Id)).OrderBy(x => x.MeasuredDepth).ToList();
            left.Select(x => (x.MeasuredDepth, x.Inclination)).ShouldBe(new[] { (0m, 0m), (1000m, 0m), (1100m, 12m) });

            // A refused set leaves the old one.
            await ShouldRefuseAsync(() => Surveys.SetStationsAsync(survey, new[] { St(0, 0), St(50, 200) }), "InclinationOutOfRange");
            (await StationRepository.GetListAsync(x => x.SurveyId == survey.Id)).Count.ShouldBe(3);

            await Surveys.SetStationsAsync(survey, Array.Empty<StationValues>());
            (await StationRepository.GetListAsync(x => x.SurveyId == survey.Id)).Count.ShouldBe(0);
        });
    }

    [Fact]
    public async Task One_survey_per_wellbore_is_definitive_and_a_plan_never_is()
    {
        var tenant = await NewTenantAsync("sv-def");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var sidetrack = await AddSidetrackAsync(d.Well, d.WellboreId, 1500);
            var first = await AddSurveyAsync(d.Well, d.WellboreId, Build());
            var onOther = await AddSurveyAsync(d.Well, sidetrack.Id, Build());
            var second = await AddSurveyAsync(d.Well, d.WellboreId, Build(), SurveyType.Gyro);

            async Task<bool> IsDefinitive(Survey survey) => (await SurveyRepository.GetAsync(survey.Id)).IsDefinitive;
            (await IsDefinitive(first)).ShouldBeFalse();
            (await IsDefinitive(second)).ShouldBeTrue();
            // The other wellbore keeps its own.
            (await IsDefinitive(onOther)).ShouldBeTrue();

            await Surveys.MakeDefinitiveAsync(await SurveyRepository.GetAsync(first.Id));
            (await IsDefinitive(first)).ShouldBeTrue();
            (await IsDefinitive(second)).ShouldBeFalse();

            await ShouldRefuseAsync(() => Surveys.CreateAsync(d.Well, d.WellboreId, Header(SurveyType.Plan), true), "PlanCannotBeDefinitive");
            var plan = await AddSurveyAsync(d.Well, d.WellboreId, Build(), SurveyType.Plan, definitive: false);
            await ShouldRefuseAsync(() => Surveys.MakeDefinitiveAsync(plan), "PlanCannotBeDefinitive");
            await ShouldRefuseAsync(async () => await Surveys.UpdateAsync(await SurveyRepository.GetAsync(first.Id), Header(SurveyType.Plan)), "PlanCannotBeDefinitive");
            (await IsDefinitive(first)).ShouldBeTrue();

            // A wellbore that is not one of this well's is refused.
            await ShouldRefuseAsync(() => Surveys.CreateAsync(d.Well, Guid.NewGuid(), Header(), false), "NotInThisWell");
        });
    }

    [Theory]
    [InlineData(TenantTier.Shared)]
    [InlineData(TenantTier.Dedicated)]
    public async Task Deleting_takes_the_stations_and_a_wellbore_or_well_takes_its_surveys(TenantTier tier)
    {
        var tenant = await NewTenantAsync($"sv-del-{tier}".ToLowerInvariant(), tier);
        var other = await NewTenantAsync($"sv-del-o-{tier}".ToLowerInvariant(), tier);
        await InTenantAsync(other, async () =>
        {
            var d = await SeedDetailAsync();
            await AddSurveyAsync(d.Well, d.WellboreId, Build());
        });
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var sidetrack = await AddSidetrackAsync(d.Well, d.WellboreId, 1500);
            var a = await AddSurveyAsync(d.Well, d.WellboreId, Build());
            await AddSurveyAsync(d.Well, d.WellboreId, Build(), SurveyType.Plan, definitive: false);
            await AddSurveyAsync(d.Well, sidetrack.Id, Build());
            (await SurveyRepository.GetCountAsync()).ShouldBe(3);
            (await StationRepository.GetCountAsync()).ShouldBe(39);

            await Surveys.DeleteAsync(a);
            (await SurveyRepository.GetCountAsync()).ShouldBe(2);
            (await StationRepository.GetCountAsync()).ShouldBe(26);

            var cleaner = GetRequiredService<WellDetailCleaner>();
            await cleaner.DeleteForWellboreAsync(sidetrack.Id, Array.Empty<Guid>());
            (await SurveyRepository.GetCountAsync()).ShouldBe(1);
            (await StationRepository.GetCountAsync()).ShouldBe(13);

            await cleaner.DeleteForWellAsync(d.Well.Id, Array.Empty<Guid>());
            (await SurveyRepository.GetCountAsync()).ShouldBe(0);
            (await StationRepository.GetCountAsync()).ShouldBe(0);
        });
        // The other tenant's survey is untouched.
        await InTenantAsync(other, async () => (await StationRepository.GetCountAsync()).ShouldBe(13));
    }
}
