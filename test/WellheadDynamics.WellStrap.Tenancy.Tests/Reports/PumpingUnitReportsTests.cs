using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.PumpingUnits;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Reports;

public class PumpingUnitReportsTests : ReportTestBase
{
    private static readonly string[] Keys = { "pumping-units", "pumping-unit-inspections", "pumping-units-due" };
    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    private static PumpingUnitValues Unit(DateOnly setOn, string maker, string designation, DateOnly? takenOff = null) => new(
        setOn, takenOff, maker, "Conventional", designation, null, null, null, Array.Empty<decimal>(), 64, 28.9m, null, null, null, null, null,
        Enumerable.Repeat(new CounterweightValues(null, null, null), 4).ToList(), MotorKind.Electric, "Ridgeline", 30, 1170, null, null, 7.5m, 36, null, null, null);

    private static InspectionValues Visit(DateOnly date, params (PumpingUnitPart Part, PartGrade Grade)[] set)
    {
        var grades = Enumerable.Repeat(PartGrade.Good, 12).ToArray();
        foreach (var (part, grade) in set)
        {
            grades[(int)part] = grade;
        }

        return new InspectionValues(date, "D. Ortiz", "Llano Unit Service", 8.3m, 64, RunningMode.Auto, 62, grades, false, date.Year == 2024 ? "Tail bearing noisy." : null);
    }

    private async Task<PumpingUnit> SetAsync(Well well, Completion completion, PumpingUnitValues values, params InspectionValues[] visits)
    {
        var manager = GetRequiredService<PumpingUnitManager>();
        var unit = await manager.CreateAsync(well, completion.Id, values);
        await GetRequiredService<IRepository<PumpingUnit, Guid>>().InsertAsync(unit, autoSave: true);
        foreach (var visit in visits)
        {
            await GetRequiredService<IRepository<PumpingUnitInspection, Guid>>().InsertAsync(await manager.AddInspectionAsync(unit, visit), autoSave: true);
        }

        return unit;
    }

    private record Site(Basics B, Well One, Well Two, Well Three);

    /// <summary>
    /// Well 1: a unit from 2008 taken off Mar 3 2019 (inspected 2015), then one set Mar 4 2019, inspected Feb 2 2024 (a Poor
    /// tail bearing, a Fair brake) and Jan 18 2026. Well 2, on the second route: a gas-engine unit with no sheaves, set Aug 2
    /// 2024 and never inspected. Well 3: one inspected Oct 30 2025.
    /// </summary>
    private async Task<Site> SeedAsync()
    {
        var b = await SeedBasicsAsync();
        var (one, c1) = await AddWellAsync(b, "1");
        var (two, c2) = await AddWellAsync(b, "2", On(b, b.Active, place: 2));
        var (three, c3) = await AddWellAsync(b, "3");
        await SetAsync(one, c1, Unit(D(2008, 6, 12), "Halvorsen", "C-160D-173-64", D(2019, 3, 3)), Visit(D(2015, 5, 5)));
        await SetAsync(one, c1, Unit(D(2019, 3, 4), "Halvorsen", "C-228D-213-86"),
            Visit(D(2024, 2, 2), (PumpingUnitPart.TailBearing, PartGrade.Poor), (PumpingUnitPart.Brake, PartGrade.Fair)), Visit(D(2026, 1, 18), (PumpingUnitPart.Belts, PartGrade.Fair)));
        await SetAsync(two, c2, Unit(D(2024, 8, 2), "Tamarack", "M-320D-256-120") with { MotorKind = MotorKind.GasEngine, MotorMaker = "Corvid", Horsepower = 60, MotorSheave = null });
        await SetAsync(three, c3, Unit(D(2012, 5, 9), "Halvorsen", "C-114D-143-64"), Visit(D(2025, 10, 30)));
        return new Site(b, one, two, three);
    }

    [Fact]
    public async Task Pumping_units_lists_what_stands_on_the_date()
    {
        var tenant = await NewTenantAsync("pur-units");
        await InTenantAsync(tenant, async () =>
        {
            await SeedAsync();
            var now = await RunAsync("pumping-units", x => x.To = D(2026, 12, 11));
            now.Info.Columns.Select(x => x.Label).ShouldBe(new[]
            {
                "Well", "Unit", "Stroke (in)", "Gear ratio", "Motor", "Expected spm", "Last inspected", "Worst", "Due"
            });
            Lines(now).ShouldBe(new[]
            {
                "Arroyo State # 1 | Halvorsen C-228D-213-86 | 64 | 28.9 | Ridgeline 30 hp | 8.4 | 2026-01-18 | Fair | 2027-01-18",
                "Arroyo State # 2 | Tamarack M-320D-256-120 | 64 | 28.9 | Corvid gas engine 60 hp |  |  |  | 2025-08-02",
                "Arroyo State # 3 | Halvorsen C-114D-143-64 | 64 | 28.9 | Ridgeline 30 hp | 8.4 | 2025-10-30 | Good | 2026-10-30"
            });

            // As it stood then: the earlier unit, with the inspections there were by that date.
            Lines(await RunAsync("pumping-units", x => x.To = D(2016, 1, 1))).ShouldBe(new[]
            {
                "Arroyo State # 1 | Halvorsen C-160D-173-64 | 64 | 28.9 | Ridgeline 30 hp | 8.4 | 2015-05-05 | Good | 2016-05-05",
                "Arroyo State # 3 | Halvorsen C-114D-143-64 | 64 | 28.9 | Ridgeline 30 hp | 8.4 |  |  | 2013-05-09"
            });
            Lines(await RunAsync("pumping-units", x => x.To = D(2019, 3, 3))).First().ShouldStartWith("Arroyo State # 1 | Halvorsen C-160D-173-64");
            Lines(await RunAsync("pumping-units", x => x.To = D(2019, 3, 4))).First().ShouldStartWith("Arroyo State # 1 | Halvorsen C-228D-213-86");
        });
    }

    [Fact]
    public async Task Inspections_are_in_the_range_newest_first_and_can_be_held_to_poor()
    {
        var tenant = await NewTenantAsync("pur-inspections");
        await InTenantAsync(tenant, async () =>
        {
            await SeedAsync();
            var all = await RunAsync("pumping-unit-inspections", x => { x.From = D(2024, 1, 1); x.To = D(2026, 12, 11); });
            Lines(all).ShouldBe(new[]
            {
                "2026-01-18 | Arroyo State # 1 | Halvorsen C-228D-213-86 | D. Ortiz, Llano Unit Service | 8.3 | 64 | Auto, 62% | Fair | Belts and sheaves (Fair) | ",
                "2025-10-30 | Arroyo State # 3 | Halvorsen C-114D-143-64 | D. Ortiz, Llano Unit Service | 8.3 | 64 | Auto, 62% | Good |  | ",
                "2024-02-02 | Arroyo State # 1 | Halvorsen C-228D-213-86 | D. Ortiz, Llano Unit Service | 8.3 | 64 | Auto, 62% | Poor | Tail bearing (Poor) · Brake (Fair) | Tail bearing noisy."
            });
            all.Info.Options.Select(x => (x.Value, x.Label)).ShouldBe(new[] { ("all", "Every inspection"), ("poor", "Only those with a Poor part") });

            var poor = await RunAsync("pumping-unit-inspections", x => { x.From = D(2022, 1, 1); x.To = D(2026, 12, 11); x.Option = "poor"; });
            Column(poor, "date").Select(Text).ShouldBe(new[] { "2024-02-02" });
            // Whole months, up to five years of them: the 2015 inspection of the earlier unit is in its own year only.
            Column(await RunAsync("pumping-unit-inspections", x => { x.From = D(2015, 1, 1); x.To = D(2015, 12, 31); }), "unit").ShouldBe(new object?[] { "Halvorsen C-160D-173-64" });
        });
    }

    [Fact]
    public async Task Due_lists_overdue_units_most_overdue_first_and_those_never_inspected()
    {
        var tenant = await NewTenantAsync("pur-due");
        await InTenantAsync(tenant, async () =>
        {
            await SeedAsync();
            var due = await RunAsync("pumping-units-due", x => x.To = D(2026, 12, 11));
            due.Info.Columns.Select(x => x.Label).ShouldBe(new[] { "Well", "Unit", "Set on", "Last inspected", "Due", "Days overdue", "Last worst" });
            Lines(due).ShouldBe(new[]
            {
                "Arroyo State # 2 | Tamarack M-320D-256-120 | 2024-08-02 |  | 2025-08-02 | 496 | Never inspected",
                "Arroyo State # 3 | Halvorsen C-114D-143-64 | 2012-05-09 | 2025-10-30 | 2026-10-30 | 42 | Good"
            });

            // On the due date itself a unit is listed with no days overdue; the day before, it is not.
            Lines(await RunAsync("pumping-units-due", x => x.To = D(2027, 1, 18))).Last().ShouldBe("Arroyo State # 1 | Halvorsen C-228D-213-86 | 2019-03-04 | 2026-01-18 | 2027-01-18 | 0 | Fair");
            Column(await RunAsync("pumping-units-due", x => x.To = D(2027, 1, 17)), "well").ShouldNotContain("Arroyo State # 1");

            // As of an earlier date, later inspections are not known, and a unit taken off is never due.
            Lines(await RunAsync("pumping-units-due", x => x.To = D(2025, 6, 1))).ShouldBe(new[]
            {
                "Arroyo State # 3 | Halvorsen C-114D-143-64 | 2012-05-09 |  | 2013-05-09 | 4406 | Never inspected",
                "Arroyo State # 1 | Halvorsen C-228D-213-86 | 2019-03-04 | 2024-02-02 | 2025-02-02 | 119 | Poor"
            });

            // A unit that stood on the date was due then, though it has been taken off since; on the day it leaves it is not.
            Lines(await RunAsync("pumping-units-due", x => x.To = D(2018, 6, 1))).ShouldBe(new[]
            {
                "Arroyo State # 3 | Halvorsen C-114D-143-64 | 2012-05-09 |  | 2013-05-09 | 1849 | Never inspected",
                "Arroyo State # 1 | Halvorsen C-160D-173-64 | 2008-06-12 | 2015-05-05 | 2016-05-05 | 757 | Good"
            });
            Column(await RunAsync("pumping-units-due", x => x.To = D(2019, 3, 3)), "unit").ShouldBe(new object?[] { "Halvorsen C-114D-143-64" });

            // The interval is the tenant's.
            await GetRequiredService<PumpingUnitInterval>().SetAsync(6);
            Column(await RunAsync("pumping-units-due", x => x.To = D(2026, 12, 11)), "well").ShouldBe(new object?[] { "Arroyo State # 2", "Arroyo State # 3", "Arroyo State # 1" });
        });
    }

    [Fact]
    public async Task A_limited_user_sees_only_their_wells_in_every_pumping_unit_report()
    {
        var tenant = await NewTenantAsync("pur-limited");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, s.B.Route2Id));
            await AsUserAsync(user, async () =>
            {
                Column(await RunAsync("pumping-units", x => x.To = D(2026, 12, 11)), "well").ShouldBe(new object?[] { "Arroyo State # 2" });
                Column(await RunAsync("pumping-units-due", x => x.To = D(2026, 12, 11)), "well").ShouldBe(new object?[] { "Arroyo State # 2" });
                Column(await RunAsync("pumping-unit-inspections", x => { x.From = D(2024, 1, 1); x.To = D(2026, 12, 11); }), "well").ShouldBeEmpty();
                return true;
            });
        });
    }

    [Fact]
    public async Task The_three_reports_are_in_the_wells_group()
    {
        var tenant = await NewTenantAsync("pur-list");
        await InTenantAsync(tenant, async () =>
        {
            var list = (await Reports.GetListAsync()).Where(x => Keys.Contains(x.Key)).ToList();
            list.Select(x => (x.Key, x.Title, x.Group, x.Dates)).ShouldBe(new[]
            {
                ("pumping-unit-inspections", "Pumping unit inspections", ReportGroup.Wells, ReportDates.MonthRange),
                ("pumping-units", "Pumping units", ReportGroup.Wells, ReportDates.AsOf),
                ("pumping-units-due", "Pumping units due", ReportGroup.Wells, ReportDates.AsOf)
            }, ignoreOrder: true);
        });
    }
}
