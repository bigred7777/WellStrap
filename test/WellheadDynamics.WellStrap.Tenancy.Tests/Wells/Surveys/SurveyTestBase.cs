using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Tenancy.Wells;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Wells.Surveys;

namespace WellheadDynamics.WellStrap.Tenancy.Wells.Surveys;

/// <summary>Helpers for tests of directional surveys: wells with a sidetrack, and surveys with a build in them.</summary>
public abstract class SurveyTestBase : WellDetailTestBase
{
    protected SurveyManager Surveys => GetRequiredService<SurveyManager>();
    protected WellPaths Paths => GetRequiredService<WellPaths>();
    protected IRepository<Survey, Guid> SurveyRepository => GetRequiredService<IRepository<Survey, Guid>>();
    protected IRepository<SurveyStation, Guid> StationRepository => GetRequiredService<IRepository<SurveyStation, Guid>>();
    protected IRepository<Well, Guid> WellRepository => GetRequiredService<IRepository<Well, Guid>>();

    protected static SurveyValues Header(SurveyType type = SurveyType.Mwd, decimal? verticalSection = null) =>
        new(new DateOnly(2025, 3, 14), type, "Ridgeline Directional", AzimuthReference.TrueNorth, verticalSection, null);

    protected static StationValues St(decimal depth, decimal inclination, decimal? azimuth = 0) => new(depth, inclination, azimuth);

    /// <summary>Vertical to 1000 ft, then 10 degrees per 100 ft to 90 degrees at 1900 ft, heading north, then level to 3000 ft.</summary>
    protected static StationValues[] Build() =>
        new[] { St(0, 0), St(1000, 0) }
            .Concat(Enumerable.Range(1, 9).Select(x => St(1000 + x * 100, x * 10)))
            .Concat(new[] { St(2500, 90), St(3000, 90) }).ToArray();

    protected async Task<Survey> AddSurveyAsync(Well well, Guid wellboreId, StationValues[] stations, SurveyType type = SurveyType.Mwd, bool definitive = true)
    {
        var survey = await Surveys.CreateAsync(well, wellboreId, Header(type), definitive);
        await Surveys.SetStationsAsync(survey, stations);
        return survey;
    }

    /// <summary>Adds a second wellbore to the well, sidetracked from the first at the depth given, or without a depth.</summary>
    protected async Task<Wellbore> AddSidetrackAsync(Well well, Guid parentWellboreId, decimal? kickOffPoint)
    {
        var bore = well.AddWellbore(GuidGenerator.Create());
        well.SetWellboreParent(bore.Id, parentWellboreId);
        bore.KickOffPoint = kickOffPoint;
        await WellRepository.UpdateAsync(well, autoSave: true);
        return bore;
    }

    protected Volo.Abp.Guids.IGuidGenerator GuidGenerator => GetRequiredService<Volo.Abp.Guids.IGuidGenerator>();
}
