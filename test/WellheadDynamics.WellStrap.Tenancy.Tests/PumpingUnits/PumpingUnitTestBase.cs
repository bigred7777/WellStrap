using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.PumpingUnits;
using WellheadDynamics.WellStrap.Tenancy.Access;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Tenancy.PumpingUnits;

/// <summary>A well with one completion, and the smallest unit and inspection that can be saved, to change from.</summary>
public abstract class PumpingUnitTestBase : AccessTestBase
{
    protected PumpingUnitManager Manager => GetRequiredService<PumpingUnitManager>();
    protected IRepository<PumpingUnit, Guid> Units => GetRequiredService<IRepository<PumpingUnit, Guid>>();
    protected IRepository<PumpingUnitInspection, Guid> Inspections => GetRequiredService<IRepository<PumpingUnitInspection, Guid>>();

    protected static DateOnly D(int year, int month, int day) => new(year, month, day);

    protected static readonly CounterweightValues NoWeight = new(null, null, null);

    protected static PumpingUnitValues Unit(DateOnly setOn, DateOnly? takenOff = null) => new(
        setOn, takenOff, null, null, null, null, null, null, Array.Empty<decimal>(), null, null, null, null, null, null, null,
        new[] { NoWeight, NoWeight, NoWeight, NoWeight }, null, null, null, null, null, null, null, null, null, null, null);

    /// <summary>A unit as the mockup has it: 1,170 rpm through 7.5 and 36 inch sheaves and a 28.9 gearbox is 8.4 strokes a minute.</summary>
    protected static PumpingUnitValues FullUnit(DateOnly setOn) => Unit(setOn) with
    {
        Maker = "Halvorsen", Type = "Conventional", Designation = "C-228D-213-86", Strokes = new[] { 54m, 64m, 74m, 86m }, StrokeInUse = 86, GearRatio = 28.9m,
        Rotation = UnitRotation.Clockwise, Counterbalance = Counterbalance.Crank, SerialNumber = "HV-40711", GearboxSerial = "G-22190", YearBuilt = 2011,
        MotorKind = MotorKind.Electric, MotorMaker = "Ridgeline", Horsepower = 30, MotorRpm = 1170, MotorFrame = "326T", MotorSerial = "RL-88213", MotorSheave = 7.5m,
        UnitSheave = 36, BeltCount = 4, BeltSize = "C-158"
    };

    protected static PartGrade[] Grades(PartGrade all = PartGrade.NotChecked, params (PumpingUnitPart Part, PartGrade Grade)[] set)
    {
        var grades = Enumerable.Repeat(all, PumpingUnitConsts.PartCount).ToArray();
        foreach (var (part, grade) in set)
        {
            grades[(int)part] = grade;
        }

        return grades;
    }

    protected static InspectionValues Inspection(DateOnly date, IReadOnlyList<PartGrade>? grades = null) =>
        new(date, null, null, null, null, null, null, grades ?? Grades(), false, null);

    protected async Task<PumpingUnit> SetAsync(Well well, Guid completionId, PumpingUnitValues values)
    {
        var unit = await Manager.CreateAsync(well, completionId, values);
        await Units.InsertAsync(unit, autoSave: true);
        return unit;
    }

    protected async Task<PumpingUnitInspection> InspectAsync(PumpingUnit unit, InspectionValues values)
    {
        var inspection = await Manager.AddInspectionAsync(unit, values);
        await Inspections.InsertAsync(inspection, autoSave: true);
        return inspection;
    }

    /// <summary>Adds a second completion to the well's wellbore and gives its id.</summary>
    protected async Task<Guid> SecondCompletionAsync(Basics b, Well well, Completion completion)
    {
        var overview = await GetRequiredService<IWellsAppService>().AddCompletionAsync(well.Id, completion.WellboreId, new SaveCompletionDto
        {
            Name = "Upper", FirstAssignment = new SaveAssignmentDto { EffectiveDate = new DateOnly(2018, 1, 1), StatusId = b.Active }
        });
        return overview.Wellbores.SelectMany(x => x.Completions).Single(x => x.Id != completion.Id).Id;
    }

    protected static async Task<BusinessException> RefusedAsync(string rule, Func<Task> action)
    {
        var refusal = await Should.ThrowAsync<BusinessException>(action);
        refusal.Code.ShouldBe($"WellStrap:PumpingUnit:{rule}");
        return refusal;
    }
}

/// <summary>The same, through the service: what a browser sends and gets.</summary>
public abstract class PumpingUnitServiceTestBase : PumpingUnitTestBase
{
    protected IPumpingUnitsAppService Service => GetRequiredService<IPumpingUnitsAppService>();

    protected static List<CounterweightDto> NoWeights => Enumerable.Range(0, 4).Select(_ => new CounterweightDto()).ToList();

    protected static SavePumpingUnitDto Save(Guid completionId, DateOnly setOn, DateOnly? takenOff = null) =>
        new() { CompletionId = completionId, SetOn = setOn, TakenOff = takenOff, Counterweights = NoWeights };

    /// <summary>The mockup's unit: expected speed 8.4.</summary>
    protected static SavePumpingUnitDto SaveFull(Guid completionId, DateOnly setOn) => new()
    {
        CompletionId = completionId, SetOn = setOn, Maker = "Halvorsen", Type = "Conventional", Designation = "C-228D-213-86", Strokes = new List<decimal> { 54, 64, 74, 86 },
        StrokeInUse = 86, GearRatio = 28.9m, Rotation = UnitRotation.Clockwise, Counterbalance = Counterbalance.Crank, SerialNumber = "HV-40711", YearBuilt = 2011,
        MotorKind = MotorKind.Electric, MotorMaker = "Ridgeline", Horsepower = 30, MotorRpm = 1170, MotorFrame = "326T", MotorSheave = 7.5m, UnitSheave = 36,
        BeltCount = 4, BeltSize = "C-158", Counterweights = NoWeights
    };

    protected static SaveInspectionDto Visit(DateOnly date, PartGrade all = PartGrade.Good, params (PumpingUnitPart Part, PartGrade Grade)[] set) =>
        new() { Date = date, Grades = Grades(all, set).ToList() };

    protected static PumpingUnitDto Current(WellPumpingUnitsDto well, Guid completionId) => well.Completions.Single(x => x.CompletionId == completionId).Current!;
}
