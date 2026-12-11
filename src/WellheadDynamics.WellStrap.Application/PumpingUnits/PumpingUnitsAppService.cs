using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.PumpingUnits;

/// <summary>Pumping units and inspections, inside the caller's access: one on a well they cannot see is "not found".</summary>
[Authorize(WellStrapPermissions.Wells.Default)]
public class PumpingUnitsAppService : WellStrapAppService, IPumpingUnitsAppService
{
    private readonly IRepository<PumpingUnit, Guid> _units;
    private readonly IRepository<PumpingUnitInspection, Guid> _inspections;
    private readonly IRepository<WellTest, Guid> _tests;
    private readonly EntryCompletions _completions;
    private readonly PumpingUnitManager _manager;
    private readonly PumpingUnitInterval _interval;

    public PumpingUnitsAppService(
        IRepository<PumpingUnit, Guid> units, IRepository<PumpingUnitInspection, Guid> inspections, IRepository<WellTest, Guid> tests,
        EntryCompletions completions, PumpingUnitManager manager, PumpingUnitInterval interval)
    {
        _units = units;
        _inspections = inspections;
        _tests = tests;
        _completions = completions;
        _manager = manager;
        _interval = interval;
    }

    public async Task<WellPumpingUnitsDto> GetForWellAsync(Guid id) => await BuildAsync((await Scope.WellAsync(id)).Id);

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellPumpingUnitsDto> CreateAsync(Guid id, SavePumpingUnitDto input)
    {
        var well = await Scope.WellAsync(id);
        var unit = await _manager.CreateAsync(well, input.CompletionId, Values(input));
        await _units.InsertAsync(unit, autoSave: true);
        return await BuildAsync(well.Id);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellPumpingUnitsDto> UpdateAsync(Guid id, SavePumpingUnitDto input)
    {
        var unit = await UnitAsync(id);
        await _manager.ChangeAsync(unit, Values(input));
        await _units.UpdateAsync(unit, autoSave: true);
        return await BuildAsync(unit.WellId);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellPumpingUnitsDto> TakeOffAsync(Guid id, TakeOffDto input)
    {
        var unit = await UnitAsync(id);
        await _manager.TakeOffAsync(unit, input.TakenOff);
        await _units.UpdateAsync(unit, autoSave: true);
        return await BuildAsync(unit.WellId);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellPumpingUnitsDto> DeleteAsync(Guid id)
    {
        var unit = await UnitAsync(id);
        await _manager.DeleteAsync(unit);
        return await BuildAsync(unit.WellId);
    }

    public async Task<WellPumpingUnitsDto> AddInspectionAsync(Guid id, SaveInspectionDto input)
    {
        await CheckAnyAsync(WellStrapPermissions.Wells.FieldEntry, WellStrapPermissions.Wells.Edit);
        var unit = await UnitAsync(id);
        var inspection = await _manager.AddInspectionAsync(unit, Values(input));
        await _inspections.InsertAsync(inspection, autoSave: true);
        return await BuildAsync(unit.WellId);
    }

    public async Task<WellPumpingUnitsDto> UpdateInspectionAsync(Guid id, SaveInspectionDto input)
    {
        await CheckAnyAsync(WellStrapPermissions.Wells.FieldEntry, WellStrapPermissions.Wells.Edit);
        var (unit, inspection) = await InspectionAsync(id);
        await _manager.ChangeInspectionAsync(unit, inspection, Values(input));
        await _inspections.UpdateAsync(inspection, autoSave: true);
        return await BuildAsync(unit.WellId);
    }

    [Authorize(WellStrapPermissions.Wells.Edit)]
    public async Task<WellPumpingUnitsDto> DeleteInspectionAsync(Guid id)
    {
        var (unit, inspection) = await InspectionAsync(id);
        await _inspections.DeleteAsync(inspection, autoSave: true);
        return await BuildAsync(unit.WellId);
    }

    public async Task<PumpingUnitSuggestionsDto> GetSuggestionsAsync()
    {
        var visible = await Scope.VisibleWellIdsAsync();
        var units = await _units.GetListAsync(x => visible == null || visible.Contains(x.WellId));
        var inspections = await _inspections.GetListAsync(x => visible == null || visible.Contains(x.WellId));
        static List<string> Typed(IEnumerable<string?> values) =>
            values.Where(x => x != null).Select(x => x!).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

        return new PumpingUnitSuggestionsDto
        {
            Makers = Typed(units.Select(x => x.Maker)), Types = Typed(units.Select(x => x.Type)), MotorMakers = Typed(units.Select(x => x.MotorMaker)),
            Companies = Typed(inspections.Select(x => x.Company)), Inspectors = Typed(inspections.Select(x => x.InspectedBy))
        };
    }

    public async Task<PumpingUnitSettingsDto> GetSettingsAsync() => new() { IntervalMonths = await _interval.GetAsync() };

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<PumpingUnitSettingsDto> UpdateSettingsAsync(PumpingUnitSettingsDto input)
    {
        await _interval.SetAsync(input.IntervalMonths);
        return new PumpingUnitSettingsDto { IntervalMonths = input.IntervalMonths };
    }

    /// <summary>The unit, if it is on a well the caller can see.</summary>
    private async Task<PumpingUnit> UnitAsync(Guid id)
    {
        var unit = await _units.GetAsync(id);
        await Scope.WellAsync(unit.WellId);
        return unit;
    }

    private async Task<(PumpingUnit Unit, PumpingUnitInspection Inspection)> InspectionAsync(Guid id)
    {
        var inspection = await _inspections.GetAsync(id);
        await Scope.WellAsync(inspection.WellId);
        return (await _units.GetAsync(inspection.UnitId), inspection);
    }

    private async Task<WellPumpingUnitsDto> BuildAsync(Guid wellId)
    {
        var completions = await _completions.OfWellAsync(wellId);
        var names = await _completions.NamesAsync(completions);
        var units = await _units.GetListAsync(x => x.WellId == wellId);
        var inspections = (await _inspections.GetListAsync(x => x.WellId == wellId)).ToLookup(x => x.UnitId);
        var completionIds = completions.Select(x => x.Id).ToList();
        var tests = (await _tests.GetListAsync(x => completionIds.Contains(x.CompletionId) && (x.StrokesPerMinute != null || x.StrokeLength != null)))
            .ToLookup(x => x.CompletionId);
        var interval = await _interval.GetAsync();
        var today = _manager.Today;

        return new WellPumpingUnitsDto
        {
            IntervalMonths = interval,
            Completions = completions.OrderBy(x => x.Number).Select(completion =>
            {
                var mine = units.Where(x => x.CompletionId == completion.Id).OrderByDescending(x => x.SetOn)
                    .Select(x => Map(x, inspections[x.Id].ToList(), interval, today)).ToList();
                var lastTest = tests[completion.Id].OrderByDescending(x => x.Date).FirstOrDefault();
                return new CompletionUnitsDto
                {
                    CompletionId = completion.Id,
                    CompletionName = names.GetValueOrDefault(completion.Id) ?? "",
                    Current = mine.FirstOrDefault(x => x.TakenOff == null),
                    Earlier = mine.Where(x => x.TakenOff != null).ToList(),
                    LastTest = lastTest == null
                        ? null
                        : new MeasuredDto { Date = lastTest.Date, StrokesPerMinute = lastTest.StrokesPerMinute, StrokeLength = lastTest.StrokeLength }
                };
            }).ToList()
        };
    }

    private static PumpingUnitValues Values(PumpingUnitFieldsDto x) => new(
        x.SetOn, x.TakenOff, x.Maker, x.Type, x.Designation, x.PeakTorque, x.StructureRating, x.MaxStroke, x.Strokes, x.StrokeInUse, x.GearRatio, x.Rotation,
        x.Counterbalance, x.SerialNumber, x.GearboxSerial, x.YearBuilt, x.Counterweights.Select(w => new CounterweightValues(w.Main, w.Auxiliary, w.FromEnd)).ToList(),
        x.MotorKind, x.MotorMaker, x.Horsepower, x.MotorRpm, x.MotorFrame, x.MotorSerial, x.MotorSheave, x.UnitSheave, x.BeltCount, x.BeltSize, x.Comments);

    private static InspectionValues Values(SaveInspectionDto x) => new(
        x.Date, x.InspectedBy, x.Company, x.StrokesPerMinute, x.StrokeLength, x.Running, x.RunTimePercent, x.Grades, x.GearOilNeedsChanging, x.Comments);

    private static PumpingUnitDto Map(PumpingUnit x, List<PumpingUnitInspection> inspections, int interval, DateOnly today)
    {
        var due = PumpingUnitRules.Due(x.SetOn, x.TakenOff, inspections.Count == 0 ? null : inspections.Max(i => i.Date), interval);
        return new PumpingUnitDto
        {
            Id = x.Id, WellId = x.WellId, CompletionId = x.CompletionId, SetOn = x.SetOn, TakenOff = x.TakenOff, Maker = x.Maker, Type = x.Type,
            Designation = x.Designation, PeakTorque = x.PeakTorque, StructureRating = x.StructureRating, MaxStroke = x.MaxStroke, Strokes = x.Strokes.ToList(),
            StrokeInUse = x.StrokeInUse, GearRatio = x.GearRatio, Rotation = x.Rotation, Counterbalance = x.Counterbalance, SerialNumber = x.SerialNumber,
            GearboxSerial = x.GearboxSerial, YearBuilt = x.YearBuilt,
            Counterweights = x.Counterweights.Select(w => new CounterweightDto { Main = w.Main, Auxiliary = w.Auxiliary, FromEnd = w.FromEnd }).ToList(),
            MotorKind = x.MotorKind, MotorMaker = x.MotorMaker, Horsepower = x.Horsepower, MotorRpm = x.MotorRpm, MotorFrame = x.MotorFrame, MotorSerial = x.MotorSerial,
            MotorSheave = x.MotorSheave, UnitSheave = x.UnitSheave, BeltCount = x.BeltCount, BeltSize = x.BeltSize, Comments = x.Comments,
            ExpectedSpm = x.ExpectedSpm, Due = due, DaysOverdue = PumpingUnitRules.DaysOverdue(due, today),
            Inspections = inspections.OrderByDescending(i => i.Date).Select(Map).ToList()
        };
    }

    private static InspectionDto Map(PumpingUnitInspection x) => new()
    {
        Id = x.Id, Date = x.Date, InspectedBy = x.InspectedBy, Company = x.Company, StrokesPerMinute = x.StrokesPerMinute, StrokeLength = x.StrokeLength,
        Running = x.Running, RunTimePercent = x.RunTimePercent, Grades = x.Grades.ToList(), GearOilNeedsChanging = x.GearOilNeedsChanging, Comments = x.Comments,
        Worst = PumpingUnitRules.Worst(x.Grades), Found = PumpingUnitRules.Found(x.Grades)
    };
}
