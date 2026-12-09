using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace WellheadDynamics.WellStrap.Wells.Surveys;

/// <summary>
/// The rules of directional surveys. A survey's stations are saved as a set. Every station of a survey
/// that measures direction says which way the hole goes, unless the hole is vertical there; an
/// inclination-only survey gives none. One survey of a wellbore is its definitive survey.
/// </summary>
public class SurveyManager : DomainService
{
    private readonly IRepository<Survey, Guid> _surveys;
    private readonly IRepository<SurveyStation, Guid> _stations;

    public SurveyManager(IRepository<Survey, Guid> surveys, IRepository<SurveyStation, Guid> stations)
    {
        _surveys = surveys;
        _stations = stations;
    }

    public async Task<Survey> CreateAsync(Well well, Guid wellboreId, SurveyValues values, bool definitive)
    {
        if (well.Wellbores.All(x => x.Id != wellboreId))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Surveys.NotInThisWell);
        }

        CheckHeader(values, definitive);
        var survey = new Survey(GuidGenerator.Create(), well.Id, wellboreId, values, CurrentTenant.Id);
        await _surveys.InsertAsync(survey, autoSave: true);
        if (definitive)
        {
            await MakeDefinitiveAsync(survey);
        }

        return survey;
    }

    public async Task UpdateAsync(Survey survey, SurveyValues values)
    {
        CheckHeader(values, survey.IsDefinitive);
        if (values.Type != survey.Type)
        {
            // The stations it already has must suit what it is becoming.
            var stations = await _stations.GetListAsync(x => x.SurveyId == survey.Id);
            CheckAzimuths(values.Type, stations.Select(x => new StationValues(x.MeasuredDepth, x.Inclination, x.Azimuth)));
        }

        survey.Set(values);
        await _surveys.UpdateAsync(survey, autoSave: true);
    }

    /// <summary>Replaces the survey's stations with these.</summary>
    public async Task SetStationsAsync(Survey survey, IReadOnlyList<StationValues> stations)
    {
        foreach (var station in stations)
        {
            if (station.MeasuredDepth is < 0 or > DetailRules.MaxDepth)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Surveys.DepthOutOfRange);
            }

            if (station.Inclination is < 0 or > SurveyStation.MaxInclination)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Surveys.InclinationOutOfRange);
            }

            if (station.Azimuth is < 0 or > 360)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Surveys.AzimuthOutOfRange);
            }
        }

        if (stations.Select(x => x.MeasuredDepth).Distinct().Count() != stations.Count)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Surveys.DuplicateDepth);
        }

        CheckAzimuths(survey.Type, stations);

        await _stations.DeleteAsync(x => x.SurveyId == survey.Id, autoSave: true);
        await _stations.InsertManyAsync(
            stations.OrderBy(x => x.MeasuredDepth).Select(x => new SurveyStation(GuidGenerator.Create(), survey.Id, x, CurrentTenant.Id)).ToList(),
            autoSave: true);
    }

    /// <summary>Makes this the wellbore's definitive survey, in place of whichever was.</summary>
    public async Task MakeDefinitiveAsync(Survey survey)
    {
        if (survey.Type == SurveyType.Plan)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Surveys.PlanCannotBeDefinitive);
        }

        var others = await _surveys.GetListAsync(x => x.WellboreId == survey.WellboreId && x.IsDefinitive && x.Id != survey.Id);
        foreach (var other in others)
        {
            other.IsDefinitive = false;
        }

        if (others.Count > 0)
        {
            await _surveys.UpdateManyAsync(others, autoSave: true);
        }

        survey.IsDefinitive = true;
        await _surveys.UpdateAsync(survey, autoSave: true);
    }

    public async Task DeleteAsync(Survey survey)
    {
        await _stations.DeleteAsync(x => x.SurveyId == survey.Id, autoSave: true);
        await _surveys.DeleteAsync(survey, autoSave: true);
    }

    private static void CheckHeader(SurveyValues values, bool definitive)
    {
        if (definitive && values.Type == SurveyType.Plan)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Surveys.PlanCannotBeDefinitive);
        }

        if (values.VerticalSectionAzimuth is < 0 or > 360)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Surveys.AzimuthOutOfRange);
        }
    }

    private static void CheckAzimuths(SurveyType type, IEnumerable<StationValues> stations)
    {
        foreach (var station in stations)
        {
            if (type == SurveyType.InclinationOnly && station.Azimuth != null)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Surveys.AzimuthNotAllowed);
            }

            if (type != SurveyType.InclinationOnly && station.Azimuth == null && station.Inclination != 0)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Surveys.AzimuthRequired);
            }
        }
    }
}
