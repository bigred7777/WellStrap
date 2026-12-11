using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.PumpingUnits;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.PumpingUnits;

public class PumpingUnitsAppServiceTests : PumpingUnitServiceTestBase
{
    [Fact]
    public async Task A_well_with_no_unit_lists_its_completions_with_none()
    {
        var tenant = await NewTenantAsync("pus-none");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var upper = await SecondCompletionAsync(b, well, completion);

            var view = await Service.GetForWellAsync(well.Id);
            view.IntervalMonths.ShouldBe(12);
            view.Completions.Select(x => x.CompletionId).ShouldBe(new[] { completion.Id, upper });
            view.Completions.ShouldAllBe(x => x.Current == null && x.Earlier.Count == 0 && x.LastTest == null && x.CompletionName != "");
        });
    }

    [Fact]
    public async Task A_unit_comes_back_with_its_expected_speed_due_date_and_inspections_newest_first()
    {
        var tenant = await NewTenantAsync("pus-unit");
        Guid wellId = default, completionId = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            (wellId, completionId) = (well.Id, completion.Id);
            var input = SaveFull(completion.Id, D(2019, 3, 4));
            input.Counterweights[0] = new CounterweightDto { Main = "3CRO", Auxiliary = "2 × 3BS", FromEnd = 6 };
            var unit = Current(await Service.CreateAsync(well.Id, input), completion.Id);
            (unit.ExpectedSpm, unit.Due, unit.PeakTorque, unit.StructureRating, unit.MaxStroke).ShouldBe((8.4m, D(2020, 3, 4), 228, 213, 86));
            unit.DaysOverdue.ShouldBe(Today.DayNumber - D(2020, 3, 4).DayNumber);

            await Service.AddInspectionAsync(unit.Id, Visit(D(2024, 2, 2), PartGrade.Good, (PumpingUnitPart.TailBearing, PartGrade.Poor), (PumpingUnitPart.Brake, PartGrade.Fair)));
            var last = Today.AddDays(-30);
            var visit = Visit(last);
            (visit.InspectedBy, visit.Company, visit.StrokesPerMinute, visit.StrokeLength, visit.Running, visit.RunTimePercent, visit.GearOilNeedsChanging, visit.Comments) =
                ("D. Ortiz", "Llano Unit Service", 8.3m, 86, RunningMode.Auto, 62, true, "Gear oil dark.");
            await Service.AddInspectionAsync(unit.Id, visit);
        });

        await InTenantAsync(tenant, async () =>
        {
            var last = Today.AddDays(-30);
            var unit = Current(await Service.GetForWellAsync(wellId), completionId);
            (unit.WellId, unit.CompletionId, unit.Maker, unit.Designation, unit.StrokeInUse, unit.MotorMaker, unit.BeltCount)
                .ShouldBe((wellId, completionId, "Halvorsen", "C-228D-213-86", 86, "Ridgeline", 4));
            unit.Strokes.ShouldBe(new[] { 54m, 64, 74, 86 });
            unit.Counterweights.Select(x => (x.Main, x.Auxiliary, x.FromEnd)).ShouldBe(new (string?, string?, decimal?)[] { ("3CRO", "2 × 3BS", 6), (null, null, null), (null, null, null), (null, null, null) });
            (unit.Due, unit.DaysOverdue).ShouldBe((last.AddMonths(12), null));

            unit.Inspections.Select(x => (x.Date, x.Worst, x.Found)).ShouldBe(new[]
            {
                (last, (PartGrade?)PartGrade.Good, ""), (D(2024, 2, 2), PartGrade.Poor, "Tail bearing (Poor) · Brake (Fair)")
            });
            var newest = unit.Inspections[0];
            (newest.InspectedBy, newest.Company, newest.StrokesPerMinute, newest.StrokeLength, newest.Running, newest.RunTimePercent, newest.GearOilNeedsChanging, newest.Comments)
                .ShouldBe(("D. Ortiz", "Llano Unit Service", 8.3m, 86, RunningMode.Auto, 62, true, "Gear oil dark."));
            newest.Grades.Count.ShouldBe(12);

            // Changing and deleting an inspection.
            var changed = Visit(D(2024, 2, 3), PartGrade.NotChecked);
            var after = Current(await Service.UpdateInspectionAsync(unit.Inspections[1].Id, changed), completionId);
            after.Inspections.Select(x => (x.Date, x.Worst)).ShouldBe(new[] { (last, (PartGrade?)PartGrade.Good), (D(2024, 2, 3), null) });
            after = Current(await Service.DeleteInspectionAsync(newest.Id), completionId);
            after.Inspections.Select(x => x.Date).ShouldBe(new[] { D(2024, 2, 3) });
            after.Due.ShouldBe(D(2025, 2, 3));

            // Changing the unit, and what a unit with a sheave missing shows.
            var update = SaveFull(completionId, D(2019, 3, 4));
            update.UnitSheave = null;
            update.Maker = "Tamarack";
            after = Current(await Service.UpdateAsync(unit.Id, update), completionId);
            (after.Maker, after.ExpectedSpm).ShouldBe(("Tamarack", null));

            (await Service.DeleteAsync(unit.Id)).Completions.Single().Current.ShouldBeNull();
            (await Inspections.CountAsync()).ShouldBe(0);
        });
    }

    [Fact]
    public async Task Taking_a_unit_off_moves_it_to_earlier_and_a_new_one_becomes_current()
    {
        var tenant = await NewTenantAsync("pus-swap");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var first = Current(await Service.CreateAsync(well.Id, SaveFull(completion.Id, D(2008, 6, 12))), completion.Id);
            await Service.AddInspectionAsync(first.Id, Visit(D(2015, 1, 1)));

            var view = (await Service.TakeOffAsync(first.Id, new TakeOffDto { TakenOff = D(2019, 3, 3) })).Completions.Single();
            view.Current.ShouldBeNull();
            view.Earlier.Select(x => (x.Id, x.TakenOff, x.Due, x.Inspections.Count)).ShouldBe(new[] { (first.Id, (DateOnly?)D(2019, 3, 3), (DateOnly?)null, 1) });

            await Service.CreateAsync(well.Id, Save(completion.Id, D(2000, 1, 1), D(2008, 6, 11)));
            view = (await Service.CreateAsync(well.Id, Save(completion.Id, D(2019, 3, 4)))).Completions.Single();
            view.Current!.SetOn.ShouldBe(D(2019, 3, 4));
            // Earlier units, newest first.
            view.Earlier.Select(x => x.SetOn).ShouldBe(new[] { D(2008, 6, 12), D(2000, 1, 1) });

            (await Should.ThrowAsync<BusinessException>(() => Service.CreateAsync(well.Id, Save(completion.Id, D(2020, 1, 1))))).Code.ShouldBe("WellStrap:PumpingUnit:AnotherUnitStands");
        });
    }

    [Fact]
    public async Task The_last_test_that_carries_a_speed_or_stroke_is_shown()
    {
        var tenant = await NewTenantAsync("pus-test");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            await Tests.SetAsync(completion, Today.AddDays(-20), new WellTestValues(Oil: 10, StrokesPerMinute: 8.5m, StrokeLength: 86), true);
            await Tests.SetAsync(completion, Today.AddDays(-5), new WellTestValues(Oil: 10), true);
            var last = (await Service.GetForWellAsync(well.Id)).Completions.Single().LastTest!;
            (last.Date, last.StrokesPerMinute, last.StrokeLength).ShouldBe((Today.AddDays(-20), 8.5m, 86));
        });
    }

    [Fact]
    public async Task The_interval_is_the_tenants_and_moves_the_due_date()
    {
        var tenant = await NewTenantAsync("pus-interval");
        Guid wellId = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            wellId = well.Id;
            await Service.CreateAsync(well.Id, Save(completion.Id, D(2019, 3, 4)));
            (await Service.GetSettingsAsync()).IntervalMonths.ShouldBe(12);

            foreach (var months in new[] { 0, 61 })
            {
                (await Should.ThrowAsync<BusinessException>(() => Service.UpdateSettingsAsync(new PumpingUnitSettingsDto { IntervalMonths = months })))
                    .Code.ShouldBe("WellStrap:PumpingUnit:IntervalOutOfRange");
            }

            using (Permissions.Deny(WellStrapPermissions.Setup))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Service.UpdateSettingsAsync(new PumpingUnitSettingsDto { IntervalMonths = 6 }));
                (await Service.GetSettingsAsync()).IntervalMonths.ShouldBe(12);
            }

            (await Service.UpdateSettingsAsync(new PumpingUnitSettingsDto { IntervalMonths = 6 })).IntervalMonths.ShouldBe(6);
        });

        await InTenantAsync(tenant, async () =>
        {
            var view = await Service.GetForWellAsync(wellId);
            (view.IntervalMonths, view.Completions.Single().Current!.Due).ShouldBe((6, D(2019, 9, 4)));
        });

        // Another tenant keeps its own.
        var other = await NewTenantAsync("pus-interval-other");
        await InTenantAsync(other, async () => (await Service.GetSettingsAsync()).IntervalMonths.ShouldBe(12));
    }

    [Fact]
    public async Task Suggestions_are_what_has_been_typed_distinct_and_sorted()
    {
        var tenant = await NewTenantAsync("pus-suggest");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (one, c1) = await AddWellAsync(b, "1");
            var (two, c2) = await AddWellAsync(b, "2");
            (await Service.GetSuggestionsAsync()).Makers.ShouldBeEmpty();

            var first = Current(await Service.CreateAsync(one.Id, SaveFull(c1.Id, D(2019, 3, 4))), c1.Id);
            var second = SaveFull(c2.Id, D(2019, 3, 4));
            (second.Maker, second.Type, second.MotorMaker) = ("Tamarack", "Conventional", "Corvid");
            await Service.CreateAsync(two.Id, second);
            var visit = Visit(D(2024, 1, 1));
            (visit.InspectedBy, visit.Company) = ("M. Reyes", "Llano Unit Service");
            await Service.AddInspectionAsync(first.Id, visit);
            visit = Visit(D(2025, 1, 1));
            (visit.InspectedBy, visit.Company) = ("D. Ortiz", "Llano Unit Service");
            await Service.AddInspectionAsync(first.Id, visit);

            var suggestions = await Service.GetSuggestionsAsync();
            suggestions.Makers.ShouldBe(new[] { "Halvorsen", "Tamarack" });
            suggestions.Types.ShouldBe(new[] { "Conventional" });
            suggestions.MotorMakers.ShouldBe(new[] { "Corvid", "Ridgeline" });
            suggestions.Inspectors.ShouldBe(new[] { "D. Ortiz", "M. Reyes" });
            suggestions.Companies.ShouldBe(new[] { "Llano Unit Service" });
        });
    }

    [Fact]
    public async Task An_inspection_changes_nothing_in_production_or_status()
    {
        var tenant = await NewTenantAsync("pus-inert");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            await TestAsync(completion, 3, 10);
            await DirectAsync(b.BatteryId, 1, 40, 0, 0);

            async Task<string> StateAsync()
            {
                var days = await GetRequiredService<IRepository<BatteryDailyProduction, Guid>>().GetListAsync();
                var allocations = await GetRequiredService<IRepository<WellDailyAllocation, Guid>>().GetListAsync();
                var assignments = (await GetRequiredService<IRepository<Completion, Guid>>().GetListAsync(includeDetails: true)).SelectMany(x => x.Assignments);
                var events = await GetRequiredService<IRepository<WellEvent, Guid>>().CountAsync();
                return string.Join("|", days.Select(x => $"{x.Date}:{x.Oil}:{x.Gas}").Concat(allocations.Select(x => $"{x.Date}:{x.Oil}:{x.OilShare}"))
                    .Concat(assignments.Select(x => $"{x.EffectiveDate}:{x.StatusId}")).Append(events.ToString()));
            }

            var before = await StateAsync();
            before.ShouldNotBeEmpty();
            var unit = Current(await Service.CreateAsync(well.Id, SaveFull(completion.Id, D(2019, 3, 4))), completion.Id);
            var visit = Visit(Today, PartGrade.Poor);
            visit.Running = RunningMode.Off;
            await Service.AddInspectionAsync(unit.Id, visit);
            await Service.TakeOffAsync(unit.Id, new TakeOffDto { TakenOff = Today });
            (await StateAsync()).ShouldBe(before);
        });
    }
}
