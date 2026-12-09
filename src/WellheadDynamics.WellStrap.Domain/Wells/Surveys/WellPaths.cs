using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace WellheadDynamics.WellStrap.Wells.Surveys;

/// <summary>
/// A survey worked out as a path from the wellhead. For a sidetrack the path runs down its parent to the
/// kick-off point and on along the sidetrack's own stations; <see cref="OwnStations"/> are the survey's
/// own. <see cref="TiedInAtSurface"/> says a sidetrack could not be placed on its parent and was worked
/// out from the wellhead instead.
/// </summary>
public record WellPath(Guid SurveyId, SurveyType Type, Trajectory Trajectory, bool TiedInAtSurface, IReadOnlyList<PathStation> OwnStations);

/// <summary>Works out the paths of a well's wellbores from their surveys. Nothing is stored.</summary>
public class WellPaths : DomainService
{
    private readonly IRepository<Survey, Guid> _surveys;
    private readonly IRepository<SurveyStation, Guid> _stations;

    public WellPaths(IRepository<Survey, Guid> surveys, IRepository<SurveyStation, Guid> stations)
    {
        _surveys = surveys;
        _stations = stations;
    }

    /// <summary>The wellbore's path: its definitive survey's. Null when it has none.</summary>
    public async Task<WellPath?> OfWellboreAsync(Well well, Guid wellboreId)
    {
        var survey = await _surveys.FirstOrDefaultAsync(x => x.WellboreId == wellboreId && x.IsDefinitive);
        return survey == null ? null : await OfSurveyAsync(well, survey);
    }

    /// <summary>Any survey as a path, definitive or not.</summary>
    public async Task<WellPath> OfSurveyAsync(Well well, Survey survey)
    {
        var (inputs, own, atSurface) = await InputsAsync(well, survey, new HashSet<Guid>());
        var trajectory = Trajectory.Calculate(inputs, verticalSectionAzimuth: (double?)survey.VerticalSectionAzimuth);
        var depths = own.Select(x => x.MeasuredDepth).ToHashSet();
        return new WellPath(survey.Id, survey.Type, trajectory, atSurface, trajectory.Stations.Where(x => depths.Contains(x.MeasuredDepth)).ToList());
    }

    /// <summary>
    /// The stations that make the path from the wellhead: for a sidetrack, its parent's down to the kick-off
    /// point, one more on the parent's path at that point, and then its own below it.
    /// </summary>
    private async Task<(List<StationInput> All, List<StationInput> Own, bool TiedInAtSurface)> InputsAsync(Well well, Survey survey, HashSet<Guid> seen)
    {
        var own = (await _stations.GetListAsync(x => x.SurveyId == survey.Id))
            .OrderBy(x => x.MeasuredDepth)
            .Select(x => new StationInput((double)x.MeasuredDepth, (double)x.Inclination, (double?)x.Azimuth)).ToList();
        var wellbore = well.Wellbores.FirstOrDefault(x => x.Id == survey.WellboreId);
        if (wellbore?.ParentWellboreId == null || !seen.Add(wellbore.Id))
        {
            return (own, own, false);
        }

        // A sidetrack. It can be placed only if it says where it left its parent and the parent's path is known.
        var parentSurvey = await _surveys.FirstOrDefaultAsync(x => x.WellboreId == wellbore.ParentWellboreId && x.IsDefinitive);
        if (wellbore.KickOffPoint == null || parentSurvey == null)
        {
            return (own, own, true);
        }

        var (parentInputs, _, _) = await InputsAsync(well, parentSurvey, seen);
        var parent = Trajectory.Calculate(parentInputs);
        if (!parent.HasPositions || own.Any(x => x.Azimuth == null && x.Inclination != 0))
        {
            return (own, own, !parent.HasPositions);
        }

        var kickOff = (double)wellbore.KickOffPoint.Value;
        var at = parent.At(kickOff);
        var below = own.Where(x => x.MeasuredDepth > kickOff).ToList();
        var all = parentInputs.Where(x => x.MeasuredDepth < kickOff)
            .Append(new StationInput(kickOff, at.Inclination, at.Azimuth))
            .Concat(below).ToList();
        return (all, below, false);
    }
}
