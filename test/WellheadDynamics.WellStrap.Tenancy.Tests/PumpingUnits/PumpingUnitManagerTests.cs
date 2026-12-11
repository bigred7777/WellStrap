using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.PumpingUnits;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.PumpingUnits;

public class PumpingUnitManagerTests : PumpingUnitTestBase
{
    [Fact]
    public async Task A_unit_with_only_a_set_on_date_is_kept_and_text_is_trimmed()
    {
        var tenant = await NewTenantAsync("pu-bare");
        Guid id = default, wellId = default, completionId = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            (wellId, completionId) = (well.Id, completion.Id);
            id = (await SetAsync(well, completion.Id, Unit(D(2019, 3, 4)) with
            {
                Maker = "  Halvorsen ", Type = " ", Comments = " Set by the yard crew. ",
                Counterweights = new[] { new CounterweightValues(" 3CRO ", " ", 6.5m), NoWeight, NoWeight, new CounterweightValues(null, "2 × 3BS", null) }
            })).Id;
        });

        await InTenantAsync(tenant, async () =>
        {
            var unit = await Units.GetAsync(id);
            (unit.WellId, unit.CompletionId, unit.SetOn, unit.TakenOff, unit.Maker, unit.Type, unit.Comments)
                .ShouldBe((wellId, completionId, D(2019, 3, 4), null, "Halvorsen", null, "Set by the yard crew."));
            unit.Strokes.ShouldBeEmpty();
            unit.Counterweights.ShouldBe(new[] { new CounterweightValues("3CRO", null, 6.5m), NoWeight, NoWeight, new CounterweightValues(null, "2 × 3BS", null) });
            (unit.GearRatio, unit.MotorKind, unit.BeltCount).ShouldBe((null, null, null));
        });
    }

    [Fact]
    public async Task The_designation_fills_the_three_ratings_only_where_they_are_empty()
    {
        var tenant = await NewTenantAsync("pu-designation");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var unit = await SetAsync(well, completion.Id, Unit(D(2019, 3, 4)) with { Designation = " C-228D-213-86 " });
            (unit.Designation, unit.PeakTorque, unit.StructureRating, unit.MaxStroke).ShouldBe(("C-228D-213-86", 228, 213, 86));

            await Manager.ChangeAsync(unit, Unit(D(2019, 3, 4)) with { Designation = "C-320D-256-120", PeakTorque = 200 });
            (unit.PeakTorque, unit.StructureRating, unit.MaxStroke).ShouldBe((200, 256, 120));

            await Manager.ChangeAsync(unit, Unit(D(2019, 3, 4)) with { Designation = "Mark II" });
            (unit.Designation, unit.PeakTorque, unit.StructureRating, unit.MaxStroke).ShouldBe(("Mark II", null, null, null));
        });
    }

    [Fact]
    public async Task Strokes_are_kept_in_order_and_the_one_in_use_must_be_one_of_them()
    {
        var tenant = await NewTenantAsync("pu-strokes");
        Guid id = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var on = D(2019, 3, 4);
            await RefusedAsync("TooManyStrokes", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { Strokes = new[] { 30m, 36, 42, 48, 54, 64, 74 } }));
            await RefusedAsync("StrokeOutOfRange", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { Strokes = new[] { 0m, 54 } }));
            await RefusedAsync("StrokeOutOfRange", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { Strokes = new[] { 401m } }));
            await RefusedAsync("StrokeOutOfRange", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { StrokeInUse = 401 }));
            await RefusedAsync("StrokeNotOffered", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { Strokes = new[] { 54m, 64 }, StrokeInUse = 70 }));

            // With none offered, the stroke in use is whatever was measured.
            var unit = await SetAsync(well, completion.Id, Unit(on) with { StrokeInUse = 70 });
            await Manager.ChangeAsync(unit, Unit(on) with { Strokes = new[] { 86m, 54, 64, 54 }, StrokeInUse = 64 });
            await Units.UpdateAsync(unit, autoSave: true);
            id = unit.Id;
        });

        await InTenantAsync(tenant, async () =>
        {
            var unit = await Units.GetAsync(id);
            unit.Strokes.ShouldBe(new[] { 54m, 64, 86 });
            unit.StrokeInUse.ShouldBe(64);
        });
    }

    [Fact]
    public async Task Two_units_of_a_completion_cannot_stand_on_the_same_day()
    {
        var tenant = await NewTenantAsync("pu-overlap");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var first = await SetAsync(well, completion.Id, Unit(D(2019, 3, 4)) with { Maker = "Halvorsen" });
            var refusal = await RefusedAsync("AnotherUnitStands", () => Manager.CreateAsync(well, completion.Id, Unit(D(2024, 1, 1))));
            (refusal.Data["Maker"], refusal.Data["SetOn"]).ShouldBe(("Halvorsen", "Mar 4, 2019"));

            await Manager.TakeOffAsync(first, D(2024, 3, 3));
            await Units.UpdateAsync(first, autoSave: true);
            await RefusedAsync("AnotherUnitStands", () => Manager.CreateAsync(well, completion.Id, Unit(D(2024, 3, 3))));
            var second = await SetAsync(well, completion.Id, Unit(D(2024, 3, 4)));

            // An earlier, closed unit entered after the others.
            await RefusedAsync("AnotherUnitStands", () => Manager.CreateAsync(well, completion.Id, Unit(D(2010, 1, 1), D(2019, 3, 4))));
            await SetAsync(well, completion.Id, Unit(D(2010, 1, 1), D(2019, 3, 3)));

            // A unit is not in its own way, and cannot be put back to standing over the next one.
            await Manager.ChangeAsync(second, Unit(D(2024, 3, 4)) with { Maker = "Tamarack" });
            await RefusedAsync("AnotherUnitStands", () => Manager.ChangeAsync(first, Unit(D(2019, 3, 4))));

            // The well's other completion has its own.
            var upper = await SecondCompletionAsync(b, well, completion);
            await SetAsync(well, upper, Unit(D(2019, 3, 4)));
        });
    }

    [Fact]
    public async Task Taken_off_is_on_or_after_set_on_and_cannot_strand_an_inspection()
    {
        var tenant = await NewTenantAsync("pu-dates");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            await RefusedAsync("TakenOffBeforeSetOn", () => Manager.CreateAsync(well, completion.Id, Unit(D(2019, 3, 4), D(2019, 3, 3))));
            var unit = await SetAsync(well, completion.Id, Unit(D(2019, 3, 4), D(2019, 3, 4)));
            await Manager.ChangeAsync(unit, Unit(D(2019, 3, 4)));
            await Units.UpdateAsync(unit, autoSave: true);
            await InspectAsync(unit, Inspection(D(2020, 6, 1)));
            await InspectAsync(unit, Inspection(D(2021, 6, 1)));

            await RefusedAsync("TakenOffBeforeSetOn", () => Manager.TakeOffAsync(unit, D(2019, 3, 3)));
            (await RefusedAsync("InspectionsOutside", () => Manager.TakeOffAsync(unit, D(2020, 5, 31)))).Data["Count"].ShouldBe(2);
            (await RefusedAsync("InspectionsOutside", () => Manager.ChangeAsync(unit, Unit(D(2020, 6, 2))))).Data["Count"].ShouldBe(1);
            await Manager.TakeOffAsync(unit, D(2021, 6, 1));
            unit.TakenOff.ShouldBe(D(2021, 6, 1));
        });
    }

    [Fact]
    public async Task An_inspection_is_within_its_units_days_not_in_the_future_and_one_for_a_date()
    {
        var tenant = await NewTenantAsync("pu-inspection-dates");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var closed = await SetAsync(well, completion.Id, Unit(D(2019, 3, 4), D(2022, 1, 1)));
            var open = await SetAsync(well, completion.Id, Unit(D(2022, 1, 2)));
            await RefusedAsync("InspectionOutsideUnit", () => Manager.AddInspectionAsync(closed, Inspection(D(2019, 3, 3))));
            await RefusedAsync("InspectionOutsideUnit", () => Manager.AddInspectionAsync(closed, Inspection(D(2022, 1, 2))));
            await RefusedAsync("InspectionInFuture", () => Manager.AddInspectionAsync(open, Inspection(Today.AddDays(1))));

            var first = await InspectAsync(closed, Inspection(D(2022, 1, 1)));
            await InspectAsync(open, Inspection(Today));
            var other = await InspectAsync(closed, Inspection(D(2021, 1, 1)));
            await RefusedAsync("InspectionDateTaken", () => Manager.AddInspectionAsync(closed, Inspection(D(2022, 1, 1))));
            await RefusedAsync("InspectionDateTaken", () => Manager.ChangeInspectionAsync(closed, other, Inspection(D(2022, 1, 1))));
            // Its own date is not taken, and the other unit's dates are its own.
            await Manager.ChangeInspectionAsync(closed, first, Inspection(D(2022, 1, 1)) with { Comments = "Looked again." });
            first.Comments.ShouldBe("Looked again.");
        });
    }

    [Fact]
    public async Task Grades_are_twelve_and_come_back_as_given()
    {
        var tenant = await NewTenantAsync("pu-grades");
        Guid id = default;
        var given = Grades(PartGrade.Good, (PumpingUnitPart.TailBearing, PartGrade.Poor), (PumpingUnitPart.Brake, PartGrade.Fair), (PumpingUnitPart.Guards, PartGrade.NotChecked));
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var unit = await SetAsync(well, completion.Id, Unit(D(2019, 3, 4)));
            var day = Inspection(D(2024, 2, 2));
            await RefusedAsync("WrongGradeCount", () => Manager.AddInspectionAsync(unit, day with { Grades = given.Take(11).ToArray() }));
            await RefusedAsync("WrongGradeCount", () => Manager.AddInspectionAsync(unit, day with { Grades = given.Append(PartGrade.Good).ToArray() }));
            await RefusedAsync("PercentOutOfRange", () => Manager.AddInspectionAsync(unit, day with { RunTimePercent = 101 }));
            await RefusedAsync("PercentOutOfRange", () => Manager.AddInspectionAsync(unit, day with { RunTimePercent = -1 }));
            (await RefusedAsync("NegativeFigure", () => Manager.AddInspectionAsync(unit, day with { StrokesPerMinute = -1 }))).Data["Field"].ShouldBe("Strokes per minute");
            (await RefusedAsync("FigureTooLarge", () => Manager.AddInspectionAsync(unit, day with { StrokeLength = 401 }))).Data["Field"].ShouldBe("Stroke length");

            id = (await InspectAsync(unit, new InspectionValues(D(2024, 2, 2), " M. Reyes ", " ", 7.1m, 74, RunningMode.Hand, 62.5m, given, true, " Tail bearing noisy. "))).Id;
        });

        await InTenantAsync(tenant, async () =>
        {
            var inspection = await Inspections.GetAsync(id);
            inspection.Grades.ShouldBe(given);
            (inspection.Date, inspection.InspectedBy, inspection.Company, inspection.StrokesPerMinute, inspection.StrokeLength, inspection.Running, inspection.RunTimePercent,
                    inspection.GearOilNeedsChanging, inspection.Comments)
                .ShouldBe((D(2024, 2, 2), "M. Reyes", null, 7.1m, 74, RunningMode.Hand, 62.5m, true, "Tail bearing noisy."));
        });
    }

    [Fact]
    public async Task Figures_cannot_be_negative_or_absurd()
    {
        var tenant = await NewTenantAsync("pu-figures");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var on = D(2019, 3, 4);
            (await RefusedAsync("NegativeFigure", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { GearRatio = -1 }))).Data["Field"].ShouldBe("Gear ratio");
            (await RefusedAsync("FigureTooLarge", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { MotorRpm = 100000 }))).Data["Field"].ShouldBe("Motor speed");
            (await RefusedAsync("NegativeFigure", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { BeltCount = -1 }))).Data["Field"].ShouldBe("Belts");
            (await RefusedAsync("FigureTooLarge", () => Manager.CreateAsync(
                well, completion.Id, Unit(on) with { Counterweights = new[] { NoWeight, new CounterweightValues(null, null, 1000), NoWeight, NoWeight } }))).Data["Field"]
                .ShouldBe("Distance from the end of the crank");
            await RefusedAsync("YearOutOfRange", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { YearBuilt = 1899 }));
            await RefusedAsync("YearOutOfRange", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { YearBuilt = Today.Year + 2 }));
            await RefusedAsync("WrongWeightCount", () => Manager.CreateAsync(well, completion.Id, Unit(on) with { Counterweights = new[] { NoWeight } }));
            await SetAsync(well, completion.Id, FullUnit(on));
        });
    }

    [Fact]
    public async Task A_completion_of_another_well_is_refused()
    {
        var tenant = await NewTenantAsync("pu-other-well");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, _) = await AddWellAsync(b, "1");
            var (_, other) = await AddWellAsync(b, "2");
            await RefusedAsync("CompletionNotOfWell", () => Manager.CreateAsync(well, other.Id, Unit(D(2019, 3, 4))));
            await RefusedAsync("CompletionNotOfWell", () => Manager.CreateAsync(well, Guid.NewGuid(), Unit(D(2019, 3, 4))));
        });
    }

    [Fact]
    public async Task Deleting_a_unit_takes_its_inspections_and_deleting_a_well_or_completion_takes_its_units()
    {
        var tenant = await NewTenantAsync("pu-delete");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var (kept, keptCompletion) = await AddWellAsync(b, "2");
            var keptUnit = await SetAsync(kept, keptCompletion.Id, Unit(D(2019, 3, 4)));
            await InspectAsync(keptUnit, Inspection(D(2020, 1, 1)));

            var unit = await SetAsync(well, completion.Id, Unit(D(2019, 3, 4)));
            await InspectAsync(unit, Inspection(D(2020, 1, 1)));
            await Manager.DeleteAsync(unit);
            (await Units.CountAsync(), await Inspections.CountAsync()).ShouldBe((1, 1));

            // A second completion with a unit, deleted on its own; then the well with the first one's.
            var upper = await SecondCompletionAsync(b, well, completion);
            await InspectAsync(await SetAsync(well, upper, Unit(D(2019, 3, 4))), Inspection(D(2020, 1, 1)));
            await InspectAsync(await SetAsync(well, completion.Id, Unit(D(2019, 3, 4))), Inspection(D(2020, 1, 1)));
            (await Units.CountAsync(), await Inspections.CountAsync()).ShouldBe((3, 3));

            await GetRequiredService<IWellsAppService>().DeleteCompletionAsync(well.Id, upper);
            (await Units.CountAsync(), await Inspections.CountAsync()).ShouldBe((2, 2));
            await GetRequiredService<IWellsAppService>().DeleteAsync(well.Id);
            (await Units.GetListAsync()).Select(x => x.Id).ShouldBe(new[] { keptUnit.Id });
            (await Inspections.GetListAsync()).ShouldAllBe(x => x.UnitId == keptUnit.Id);
        });
    }
}
