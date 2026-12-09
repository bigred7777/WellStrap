using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.Tenancy.Wells.Surveys;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Wells.Surveys;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

public class DemoSurveyTests : SurveyTestBase
{
    private IDemoDataAppService Demo => GetRequiredService<IDemoDataAppService>();
    private IWellDetailAppService Detail => GetRequiredService<IWellDetailAppService>();

    [Fact]
    public async Task A_demo_load_has_surveys_and_they_give_paths_and_true_vertical_depths()
    {
        var tenant = await NewTenantAsync("demo-survey");
        await InTenantAsync(tenant, () => Demo.LoadAsync());
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddSurveys.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddSurveysAsync())).Code.ShouldBe("WellStrap:DemoData:SurveysAlreadyLoaded");

            var surveys = await SurveyRepository.GetListAsync();
            surveys.Count(x => x.Type == SurveyType.Mwd).ShouldBe(2);
            surveys.Count(x => x.Type == SurveyType.Plan).ShouldBe(2);
            surveys.Count(x => x.Type == SurveyType.InclinationOnly).ShouldBe(1);

            foreach (var survey in surveys.Where(x => x.Type == SurveyType.Mwd))
            {
                var detail = await Detail.GetAsync(survey.WellId);
                var bore = detail.Wellbores.Single(x => x.Id == survey.WellboreId);
                bore.Path.ShouldNotBeNull();
                bore.Path!.HasPositions.ShouldBeTrue();
                bore.Path.TiedInAtSurface.ShouldBeFalse();
                bore.Path.Summary.LandsAbout.ShouldNotBeNull();
                bore.TotalDepthTvd!.Value.ShouldBeLessThan((double)bore.TotalDepth!.Value - 500);
                bore.TotalDepthTvdIsProjected.ShouldBeTrue();
                var perforations = bore.Completions.SelectMany(x => x.Perforations).ToList();
                perforations.ShouldNotBeEmpty();
                perforations.ShouldAllBe(x => x.TopTvd != null && x.TopTvd <= (double)x.Top);
                // The demo makes no survey warnings of its own.
                detail.Warnings.ShouldAllBe(x => x.Tab != "surveys");

                var read = await Detail.GetSurveyAsync(survey.WellId, survey.Id);
                read.PlanPoints.ShouldNotBeNull();
                read.Stations.Count.ShouldBeGreaterThan(20);
            }

            // The sidetrack is placed on its parent.
            var wells = await WellRepository.GetListAsync(includeDetails: true);
            var sidetracked = surveys.Where(x => x.Type == SurveyType.Mwd)
                .Single(x => wells.Single(w => w.Id == x.WellId).GetWellbore(x.WellboreId).ParentWellboreId != null);
            (await Detail.GetSurveyAsync(sidetracked.WellId, sidetracked.Id)).ParentPoints.ShouldNotBeNull();
        });
    }
}
