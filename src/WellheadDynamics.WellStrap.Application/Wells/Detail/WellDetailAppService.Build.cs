using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;

namespace WellheadDynamics.WellStrap.Wells;

public partial class WellDetailAppService
{
    private async Task<WellDetailDto> BuildAsync(Well well, DateOnly? asOf = null)
    {
        var date = asOf ?? _downhole.Today;
        var wellId = well.Id;

        var completions = await _completions.GetListAsync(x => x.WellId == wellId, includeDetails: false);
        var strings = await _strings.GetListAsync(x => x.WellId == wellId, includeDetails: true);
        var holeSections = await _holeSections.GetListAsync(x => x.WellId == wellId);
        var cementJobs = await _cementJobs.GetListAsync(x => x.WellId == wellId, includeDetails: true);
        var perforations = await _perforations.GetListAsync(x => x.WellId == wellId);
        var plugs = await _plugs.GetListAsync(x => x.WellId == wellId);
        var formationTops = await _formationTops.GetListAsync(x => x.WellId == wellId);
        var fluidLevels = await _fluidLevels.GetListAsync(x => x.WellId == wellId);

        var stringTypes = (await _stringTypes.GetListAsync()).ToDictionary(x => x.Id);
        var componentTypes = (await _componentTypes.GetListAsync()).ToDictionary(x => x.Id);
        var plugTypes = (await _plugTypes.GetListAsync()).ToDictionary(x => x.Id);
        var topMethods = (await _topMethods.GetListAsync()).ToDictionary(x => x.Id);
        var formationIds = formationTops.Select(x => x.FormationId).Distinct().ToList();
        var formations = (await _items.GetListAsync(x => formationIds.Contains(x.Id))).ToDictionary(x => x.Id);

        NamedRef StringTypeRef(Guid id) =>
            stringTypes.TryGetValue(id, out var t)
                ? new NamedRef { Id = id, Name = t.Name, IsActive = t.IsActive, Code = t.Code }
                : new NamedRef { Id = id, Name = "", IsActive = false };

        StringDto MapString(TubularString s)
        {
            var depths = s.ComputeDepths().ToDictionary(x => x.ComponentId);
            return new StringDto
            {
                Id = s.Id,
                WellboreId = s.WellboreId,
                CompletionId = s.CompletionId,
                StringType = StringTypeRef(s.StringTypeId),
                Kind = s.Kind,
                RunDate = s.RunDate,
                PulledDate = s.PulledDate,
                TopDepth = s.TopDepth,
                BottomDepth = s.BottomDepth,
                IsInHole = s.IsInHoleOn(date),
                Comments = s.Comments,
                Components = s.Components.OrderBy(c => c.Sequence).Select(c =>
                {
                    componentTypes.TryGetValue(c.ComponentTypeId, out var type);
                    return new ComponentDto
                    {
                        Id = c.Id,
                        Sequence = c.Sequence,
                        ComponentTypeId = c.ComponentTypeId,
                        ComponentType = new NamedRef { Id = c.ComponentTypeId, Name = type?.Name ?? "", IsActive = type?.IsActive ?? false },
                        IsMainPipe = type?.IsMainPipe ?? false,
                        Symbol = type?.Symbol ?? ComponentSymbol.Generic,
                        Quantity = c.Quantity,
                        Length = c.Length,
                        Top = depths[c.Id].Top,
                        Bottom = depths[c.Id].Bottom,
                        OutsideDiameter = c.OutsideDiameter,
                        InsideDiameter = c.InsideDiameter,
                        Weight = c.Weight,
                        Grade = c.Grade,
                        Connection = c.Connection,
                        Coating = c.Coating,
                        Manufacturer = c.Manufacturer,
                        Model = c.Model,
                        SerialNumber = c.SerialNumber,
                        Comments = c.Comments
                    };
                }).ToList()
            };
        }

        int TypeOrder(TubularString s) => stringTypes.TryGetValue(s.StringTypeId, out var t) ? t.SortOrder : int.MaxValue;

        // Outermost type first; within a type, the newest string first.
        List<StringDto> StringsOf(IEnumerable<TubularString> source) =>
            source.OrderBy(TypeOrder).ThenByDescending(x => x.RunDate).Select(MapString).ToList();

        var result = new WellDetailDto { WellId = wellId, AsOf = date };

        foreach (var bore in well.Wellbores.OrderBy(x => x.Number))
        {
            var boreDto = new WellboreDetailDto
            {
                Id = bore.Id,
                Number = bore.Number,
                Name = bore.Name,
                TotalDepth = bore.TotalDepth,
                PlugBackDepth = bore.PlugBackDepth,
                KickOffPoint = bore.KickOffPoint,
                ParentWellboreId = bore.ParentWellboreId,
                KellyBushingHeight = bore.KellyBushingHeight,
                DepthReference = bore.DepthReference,
                Strings = StringsOf(strings.Where(x => x.WellboreId == bore.Id && x.CompletionId == null)),
                HoleSections = holeSections.Where(x => x.WellboreId == bore.Id).OrderBy(x => x.Top).Select(x => new HoleSectionDto
                {
                    Id = x.Id, WellboreId = x.WellboreId, Top = x.Top, Bottom = x.Bottom, Diameter = x.Diameter, Comments = x.Comments
                }).ToList(),
                CementJobs = cementJobs.Where(x => x.WellboreId == bore.Id).OrderBy(x => x.Top).Select(x =>
                {
                    var cemented = x.StringId == null ? null : strings.FirstOrDefault(s => s.Id == x.StringId);
                    topMethods.TryGetValue(x.TopMethodId ?? Guid.Empty, out var method);
                    return new CementJobDto
                    {
                        Id = x.Id,
                        WellboreId = x.WellboreId,
                        StringId = x.StringId,
                        String = cemented == null ? null : StringTypeRef(cemented.StringTypeId).WithId(cemented.Id),
                        Top = x.Top,
                        Bottom = x.Bottom,
                        TopMethodId = x.TopMethodId,
                        TopMethod = method == null ? null : new NamedRef { Id = method.Id, Name = method.Name, IsActive = method.IsActive },
                        JobDate = x.JobDate,
                        Comments = x.Comments,
                        Stages = x.Stages.OrderBy(s => s.Sequence).Select(s => new CementStageDto
                        {
                            Kind = s.Kind, Sacks = s.Sacks, CementClass = s.CementClass, SlurryWeight = s.SlurryWeight,
                            Yield = s.Yield, Comments = s.Comments
                        }).ToList()
                    };
                }).ToList(),
                Plugs = plugs.Where(x => x.WellboreId == bore.Id).OrderBy(x => x.Top).Select(x =>
                {
                    plugTypes.TryGetValue(x.PlugTypeId, out var type);
                    return new PlugDto
                    {
                        Id = x.Id,
                        WellboreId = x.WellboreId,
                        PlugTypeId = x.PlugTypeId,
                        PlugType = new NamedRef { Id = x.PlugTypeId, Name = type?.Name ?? "", IsActive = type?.IsActive ?? false },
                        Symbol = type?.Symbol ?? PlugSymbol.Generic,
                        Top = x.Top,
                        Bottom = x.Bottom,
                        Diameter = x.Diameter,
                        BlocksWellbore = x.BlocksWellbore,
                        SetDate = x.SetDate,
                        RemovedDate = x.RemovedDate,
                        Comments = x.Comments,
                        IsInHole = x.IsInHoleOn(date)
                    };
                }).ToList(),
                FormationTops = formationTops.Where(x => x.WellboreId == bore.Id).OrderBy(x => x.Top).Select(x =>
                {
                    formations.TryGetValue(x.FormationId, out var formation);
                    return new FormationTopDto
                    {
                        Id = x.Id,
                        WellboreId = x.WellboreId,
                        FormationId = x.FormationId,
                        Formation = new NamedRef { Id = x.FormationId, Name = formation?.Name ?? "", IsActive = formation?.IsActive ?? false },
                        Top = x.Top,
                        Bottom = x.Bottom,
                        Comments = x.Comments
                    };
                }).ToList(),
                Completions = completions.Where(c => c.WellboreId == bore.Id).OrderBy(c => c.Number).Select(c => new CompletionDetailDto
                {
                    Id = c.Id,
                    Number = c.Number,
                    Name = c.Name,
                    Strings = StringsOf(strings.Where(x => x.CompletionId == c.Id)),
                    Perforations = perforations.Where(x => x.CompletionId == c.Id).OrderBy(x => x.Top).Select(x => new PerforationDto
                    {
                        Id = x.Id,
                        CompletionId = x.CompletionId,
                        Top = x.Top,
                        Bottom = x.Bottom,
                        OpenedDate = x.OpenedDate,
                        ClosedDate = x.ClosedDate,
                        IsOpenHole = x.IsOpenHole,
                        ShotsPerFoot = x.ShotsPerFoot,
                        TotalShots = x.TotalShots,
                        HoleDiameter = x.HoleDiameter,
                        GunType = x.GunType,
                        Name = x.Name,
                        Comments = x.Comments,
                        IsOpen = x.IsOpenOn(date)
                    }).ToList(),
                    FluidLevels = fluidLevels.Where(x => x.CompletionId == c.Id).OrderByDescending(x => x.Date).ThenBy(x => x.Kind)
                        .Select(x => new FluidLevelDto
                        {
                            Id = x.Id, CompletionId = x.CompletionId, Date = x.Date, Depth = x.Depth, Kind = x.Kind,
                            IsStable = x.IsStable, Comments = x.Comments
                        }).ToList()
                }).ToList()
            };
            result.Wellbores.Add(boreDto);
        }

        var surveyed = await AddSurveysAsync(well, result);

        // Warnings are worked out from the same records, for the same date.
        var snapshot = new WellSnapshot(well.Wellbores.Select(bore => new WellboreSnapshot(
            bore.Id,
            bore.TotalDepth,
            strings.Where(x => x.WellboreId == bore.Id).Select(x =>
            {
                var depths = x.ComputeDepths().ToDictionary(c => c.ComponentId);
                stringTypes.TryGetValue(x.StringTypeId, out var type);
                return new StringSnapshot(
                    x.Id, type?.Name ?? "String", x.Kind, type?.SortOrder ?? int.MaxValue, x.IsInHoleOn(date), x.TopDepth, x.BottomDepth,
                    x.Components.OrderBy(c => c.Sequence).Select(c =>
                    {
                        componentTypes.TryGetValue(c.ComponentTypeId, out var componentType);
                        return new ComponentSnapshot(
                            c.Id, componentType?.Name ?? "Component", componentType?.IsMainPipe ?? false,
                            depths[c.Id].Top, depths[c.Id].Bottom, c.OutsideDiameter, c.InsideDiameter);
                    }).ToList());
            }).ToList(),
            holeSections.Where(x => x.WellboreId == bore.Id).Select(x => new HoleSnapshot(x.Top, x.Bottom, x.Diameter)).ToList(),
            cementJobs.Where(x => x.WellboreId == bore.Id).Select(x => new CementSnapshot(x.Id, x.Bottom)).ToList(),
            perforations.Where(x => x.WellboreId == bore.Id)
                .Select(x => new PerforationSnapshot(x.Id, x.IsOpenOn(date), x.IsOpenHole, x.Top, x.Bottom)).ToList(),
            plugs.Where(x => x.WellboreId == bore.Id).Select(x =>
            {
                plugTypes.TryGetValue(x.PlugTypeId, out var type);
                return new PlugSnapshot(x.Id, type?.Name ?? "Plug", x.IsInHoleOn(date), x.Top, x.Bottom);
            }).ToList(),
            surveyed.GetValueOrDefault(bore.Id))).ToList());

        result.Warnings = WellChecker.Check(snapshot).Select(x => new WellWarningDto
        {
            Kind = (int)x.Kind,
            RecordType = x.RecordType,
            RecordId = x.RecordId,
            WellboreId = x.WellboreId,
            Message = x.Message,
            Tab = x.RecordType switch
            {
                WellChecker.CementJobRecord => "hole",
                WellChecker.PerforationRecord => "perforations",
                WellChecker.PlugRecord => "plugs",
                WellChecker.SurveyRecord => "surveys",
                _ => "strings"
            }
        }).ToList();

        return result;
    }
}

internal static class NamedRefExtensions
{
    /// <summary>The same name, pointing at a different record (a string named by its type).</summary>
    public static NamedRef WithId(this NamedRef source, Guid id) =>
        new() { Id = id, Name = source.Name, IsActive = source.IsActive, Code = source.Code };
}
