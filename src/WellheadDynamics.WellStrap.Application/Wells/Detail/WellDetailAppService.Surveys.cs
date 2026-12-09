using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells.Surveys;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>Directional surveys, and what is worked out from them: the path, and true vertical depths.</summary>
public partial class WellDetailAppService
{
    /// <summary>How far apart, at most, the points of a path handed to the screens are, in feet of hole.</summary>
    private const double PathStep = 50;

    private IRepository<Survey, Guid> SurveyRepository => LazyServiceProvider.GetRequiredService<IRepository<Survey, Guid>>();
    private IRepository<SurveyStation, Guid> StationRepository => LazyServiceProvider.GetRequiredService<IRepository<SurveyStation, Guid>>();
    private SurveyManager SurveyManager => LazyServiceProvider.GetRequiredService<SurveyManager>();
    private WellPaths WellPaths => LazyServiceProvider.GetRequiredService<WellPaths>();

    public async Task<SurveyDetailDto> GetSurveyAsync(Guid id, Guid surveyId)
    {
        var well = await Scope.WellAsync(id);
        var survey = Owned(await SurveyRepository.GetAsync(surveyId), x => x.WellId, id);
        var bore = well.GetWellbore(survey.WellboreId);
        var stations = await StationRepository.GetListAsync(x => x.SurveyId == surveyId);
        var path = await WellPaths.OfSurveyAsync(well, survey);
        var trajectory = path.Trajectory;
        var to = (double)(bore.TotalDepth ?? 0);

        var result = new SurveyDetailDto
        {
            Survey = Map(survey, stations),
            VerticalSectionAzimuth = Round(trajectory.VerticalSectionAzimuth),
            VerticalSectionAzimuthWasGiven = trajectory.VerticalSectionAzimuthWasGiven,
            HasPositions = trajectory.HasPositions,
            TiedInAtSurface = path.TiedInAtSurface,
            Summary = Map(Summary(path)),
            Stations = path.OwnStations.Select(x => new PathStationDto
            {
                MeasuredDepth = x.MeasuredDepth,
                Inclination = x.Inclination,
                Azimuth = x.Azimuth,
                CourseLength = Round(x.CourseLength),
                Tvd = Round(x.Tvd),
                North = Round(x.North),
                East = Round(x.East),
                VerticalSection = Round(x.VerticalSection),
                ClosureDistance = Round(x.ClosureDistance),
                ClosureDirection = Round(x.ClosureDirection),
                DoglegSeverity = Round(x.DoglegSeverity)
            }).ToList(),
            Points = Points(trajectory, to)
        };

        if (!trajectory.HasPositions)
        {
            return result;
        }

        // The paths it is drawn against are put on this survey's section, so the three share one picture.
        var others = await SurveyRepository.GetListAsync(x => x.WellboreId == survey.WellboreId && x.Id != surveyId);
        var plan = others.Where(x => x.Type == SurveyType.Plan).OrderByDescending(x => x.SurveyDate).FirstOrDefault();
        if (plan != null && survey.Type != SurveyType.Plan)
        {
            result.PlanPoints = await ComparedAsync(well, plan, trajectory.VerticalSectionAzimuth, 0);
        }

        if (bore.ParentWellboreId != null && !path.TiedInAtSurface)
        {
            var parent = await SurveyRepository.FirstOrDefaultAsync(x => x.WellboreId == bore.ParentWellboreId && x.IsDefinitive);
            if (parent != null)
            {
                result.ParentPoints = await ComparedAsync(well, parent, trajectory.VerticalSectionAzimuth, 0);
            }
        }

        return result;
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> AddSurveyAsync(Guid id, SaveSurveyDto input)
    {
        var well = await Scope.WellAsync(id);
        var survey = await SurveyManager.CreateAsync(well, input.WellboreId, ToValues(input), input.IsDefinitive);
        if (input.Stations is { Count: > 0 })
        {
            await SurveyManager.SetStationsAsync(survey, input.Stations.Select(ToValues).ToList());
        }

        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> UpdateSurveyAsync(Guid id, Guid surveyId, SaveSurveyDto input)
    {
        var well = await Scope.WellAsync(id);
        var survey = Owned(await SurveyRepository.GetAsync(surveyId), x => x.WellId, id);
        await SurveyManager.UpdateAsync(survey, ToValues(input));
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> SaveSurveyStationsAsync(Guid id, Guid surveyId, SaveStationsDto input)
    {
        var well = await Scope.WellAsync(id);
        var survey = Owned(await SurveyRepository.GetAsync(surveyId), x => x.WellId, id);
        await SurveyManager.SetStationsAsync(survey, input.Stations.Select(ToValues).ToList());
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellDetailDto> MakeSurveyDefinitiveAsync(Guid id, Guid surveyId)
    {
        var well = await Scope.WellAsync(id);
        var survey = Owned(await SurveyRepository.GetAsync(surveyId), x => x.WellId, id);
        await SurveyManager.MakeDefinitiveAsync(survey);
        return await BuildAsync(well);
    }

    [Authorize(WellStrapPermissions.Wells.Delete)]
    public async Task<WellDetailDto> DeleteSurveyAsync(Guid id, Guid surveyId)
    {
        var well = await Scope.WellAsync(id);
        var survey = Owned(await SurveyRepository.GetAsync(surveyId), x => x.WellId, id);
        await SurveyManager.DeleteAsync(survey);
        return await BuildAsync(well);
    }

    /// <summary>
    /// Adds to a well's detail what its surveys give: each wellbore's surveys, the path of the definitive
    /// one, and true vertical depths beside the measured depths of its records. Returns what the warnings
    /// need to know of each wellbore's definitive survey.
    /// </summary>
    private async Task<Dictionary<Guid, SurveySnapshot>> AddSurveysAsync(Well well, WellDetailDto detail)
    {
        var snapshots = new Dictionary<Guid, SurveySnapshot>();
        var surveys = await SurveyRepository.GetListAsync(x => x.WellId == well.Id);
        if (surveys.Count == 0)
        {
            return snapshots;
        }

        var ids = surveys.Select(x => x.Id).ToList();
        var stations = (await StationRepository.GetListAsync(x => ids.Contains(x.SurveyId))).ToLookup(x => x.SurveyId);
        foreach (var bore in detail.Wellbores)
        {
            bore.Surveys = surveys.Where(x => x.WellboreId == bore.Id)
                .OrderByDescending(x => x.SurveyDate).ThenByDescending(x => x.CreationTime)
                .Select(x => Map(x, stations[x.Id])).ToList();

            var definitive = surveys.FirstOrDefault(x => x.WellboreId == bore.Id && x.IsDefinitive);
            if (definitive == null)
            {
                continue;
            }

            var path = await WellPaths.OfSurveyAsync(well, definitive);
            var trajectory = path.Trajectory;
            var summary = Summary(path);
            snapshots[bore.Id] = new SurveySnapshot(
                definitive.Id, stations[definitive.Id].Select(x => (decimal?)x.MeasuredDepth).Max(), path.TiedInAtSurface);
            if (summary == null)
            {
                // A definitive survey with no stations yet says nothing about the hole.
                continue;
            }

            bore.Path = new WellPathDto
            {
                SurveyId = definitive.Id,
                HasPositions = trajectory.HasPositions,
                FromInclinationOnly = definitive.Type == SurveyType.InclinationOnly,
                VerticalSectionAzimuth = Round(trajectory.VerticalSectionAzimuth),
                LastStationDepth = summary.DeepestStation,
                TiedInAtSurface = path.TiedInAtSurface,
                Summary = Map(summary)!,
                Points = Points(trajectory, (double)(bore.TotalDepth ?? 0))
            };

            (double? Tvd, bool Projected) At(decimal? depth)
            {
                if (depth == null)
                {
                    return (null, false);
                }

                var point = trajectory.At((double)depth.Value);
                return (Round(point.Tvd), point.IsProjected);
            }

            foreach (var perforation in bore.Completions.SelectMany(x => x.Perforations))
            {
                var (top, bottom) = (At(perforation.Top), At(perforation.Bottom));
                (perforation.TopTvd, perforation.BottomTvd, perforation.TvdIsProjected) = (top.Tvd, bottom.Tvd, top.Projected || bottom.Projected);
            }

            foreach (var plug in bore.Plugs)
            {
                var (top, bottom) = (At(plug.Top), At(plug.Bottom));
                (plug.TopTvd, plug.BottomTvd, plug.TvdIsProjected) = (top.Tvd, bottom.Tvd, top.Projected || bottom.Projected);
            }

            foreach (var formation in bore.FormationTops)
            {
                var (top, bottom) = (At(formation.Top), At(formation.Bottom));
                (formation.TopTvd, formation.BottomTvd, formation.TvdIsProjected) = (top.Tvd, bottom.Tvd, top.Projected || bottom.Projected);
            }

            (bore.TotalDepthTvd, bore.TotalDepthTvdIsProjected) = At(bore.TotalDepth);
        }

        return snapshots;
    }

    /// <summary>The summary of the survey's own stations: a sidetrack's does not speak for its parent's hole above it.</summary>
    private static PathSummary? Summary(WellPath path)
    {
        if (path.OwnStations.Count == 0)
        {
            return null;
        }

        if (path.OwnStations.Count == path.Trajectory.Stations.Count)
        {
            return path.Trajectory.Summary;
        }

        var own = path.OwnStations;
        var last = own[^1];
        var steepest = own.Aggregate((best, x) => x.Inclination > best.Inclination ? x : best);
        var sharpest = path.Trajectory.HasPositions ? own.Aggregate((best, x) => x.DoglegSeverity > best.DoglegSeverity + 1e-9 ? x : best) : null;
        var whole = path.Trajectory.Summary!;
        return new PathSummary(
            last.MeasuredDepth, last.Tvd, steepest.Inclination, steepest.MeasuredDepth, sharpest?.DoglegSeverity, sharpest?.MeasuredDepth,
            whole.KicksOffAbout, whole.LandsAbout, whole.LateralLength);
    }

    private async Task<List<PathPointDto>> ComparedAsync(Well well, Survey survey, double sectionAzimuth, double to)
    {
        var stations = await StationRepository.GetListAsync(x => x.SurveyId == survey.Id);
        if (stations.Count == 0)
        {
            return new List<PathPointDto>();
        }

        var path = await WellPaths.OfSurveyAsync(well, survey);
        if (!path.Trajectory.HasPositions)
        {
            return new List<PathPointDto>();
        }

        var (cos, sin) = (Math.Cos(sectionAzimuth * Math.PI / 180), Math.Sin(sectionAzimuth * Math.PI / 180));
        return path.Trajectory.Sample(to, PathStep).Select(x => new PathPointDto
        {
            MeasuredDepth = Round(x.MeasuredDepth),
            Tvd = Round(x.Tvd),
            North = Round(x.North),
            East = Round(x.East),
            VerticalSection = Round(x.North * cos + x.East * sin),
            Inclination = Round(x.Inclination),
            IsProjected = x.IsProjected
        }).ToList();
    }

    private static List<PathPointDto> Points(Trajectory trajectory, double to) =>
        trajectory.IsEmpty
            ? new List<PathPointDto>()
            : trajectory.Sample(to, PathStep).Select(x => new PathPointDto
            {
                MeasuredDepth = Round(x.MeasuredDepth),
                Tvd = Round(x.Tvd),
                North = Round(x.North),
                East = Round(x.East),
                VerticalSection = Round(x.VerticalSection),
                Inclination = Round(x.Inclination),
                IsProjected = x.IsProjected
            }).ToList();

    private static SurveyDto Map(Survey x, IEnumerable<SurveyStation> stations)
    {
        var list = stations.ToList();
        return new SurveyDto
        {
            Id = x.Id,
            WellboreId = x.WellboreId,
            SurveyDate = x.SurveyDate,
            Type = x.Type,
            Company = x.Company,
            AzimuthReference = x.AzimuthReference,
            VerticalSectionAzimuth = x.VerticalSectionAzimuth,
            IsDefinitive = x.IsDefinitive,
            Comments = x.Comments,
            StationCount = list.Count,
            DeepestStation = list.Count == 0 ? null : list.Max(s => s.MeasuredDepth)
        };
    }

    private static PathSummaryDto? Map(PathSummary? x) => x == null
        ? null
        : new PathSummaryDto
        {
            DeepestStation = x.DeepestStation,
            TvdThere = Round(x.TvdThere),
            GreatestInclination = x.GreatestInclination,
            GreatestInclinationDepth = x.GreatestInclinationDepth,
            GreatestDogleg = Round(x.GreatestDogleg),
            GreatestDoglegDepth = x.GreatestDoglegDepth,
            KicksOffAbout = x.KicksOffAbout,
            LandsAbout = x.LandsAbout,
            LateralLength = x.LateralLength
        };

    private static SurveyValues ToValues(SaveSurveyDto x) =>
        new(x.SurveyDate, x.Type, x.Company, x.AzimuthReference, x.VerticalSectionAzimuth, x.Comments);

    private static StationValues ToValues(StationDto x) => new(x.MeasuredDepth, x.Inclination, x.Azimuth);

    /// <summary>To the hundredth: what is handed to the screens is for showing and drawing.</summary>
    private static double Round(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static double? Round(double? value) => value == null ? null : Round(value.Value);
}
