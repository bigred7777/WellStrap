using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.PumpingUnits;
using WellheadDynamics.WellStrap.Tenancy.Production;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

public class DemoPumpingUnitTests : ProductionTestBase
{
    private IDemoDataAppService Demo => GetRequiredService<IDemoDataAppService>();

    [Fact]
    public async Task A_full_demo_load_gives_a_third_of_the_wells_a_unit_with_inspections_and_some_are_due()
    {
        var tenant = await NewTenantAsync("demo-units");
        await InTenantAsync(tenant, () => Demo.LoadAsync());
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddPumpingUnits.ShouldBeFalse();
            var wells = await GetRequiredService<IRepository<Well, Guid>>().CountAsync();
            var units = await GetRequiredService<IRepository<PumpingUnit, Guid>>().GetListAsync();
            var inspections = await GetRequiredService<IRepository<PumpingUnitInspection, Guid>>().GetListAsync();

            // Every third well, one unit each, standing.
            units.Count.ShouldBe((wells + 2) / 3);
            units.Select(x => x.WellId).ShouldBeUnique();
            units.ShouldAllBe(x => x.TakenOff == null && x.SetOn <= Today && x.Maker != null && x.MotorMaker != null && x.StrokeInUse != null && x.Strokes.Contains(x.StrokeInUse!.Value));
            // Every designation reads the usual way and gave the unit its ratings; every unit has an expected speed a pump could run at.
            units.ShouldAllBe(x => PumpingUnitRules.Ratings(x.Designation) != null && x.PeakTorque != null && x.MaxStroke != null);
            units.ShouldAllBe(x => x.ExpectedSpm >= 4 && x.ExpectedSpm <= 14);
            units.Select(x => x.Maker).Distinct().Count().ShouldBe(4);
            units.Select(x => x.Designation).Distinct().Count().ShouldBe(5);

            // One to three inspections a year apart, each inside its unit's days, the last within eighteen months; a few units have none.
            var byUnit = inspections.ToLookup(x => x.UnitId);
            var setOn = units.ToDictionary(x => x.Id, x => x.SetOn);
            inspections.ShouldAllBe(x => x.Date >= setOn[x.UnitId] && x.Date <= Today && x.InspectedBy != null && x.StrokesPerMinute != null);
            units.Count(x => byUnit[x.Id].Any()).ShouldBeGreaterThan(units.Count * 2 / 3);
            units.ShouldContain(x => !byUnit[x.Id].Any());
            units.Where(x => byUnit[x.Id].Any()).ShouldAllBe(x => byUnit[x.Id].Count() <= 3 && byUnit[x.Id].Max(i => i.Date) > Today.AddMonths(-19));

            // Something to look at: Fair and Poor parts, and units overdue at twelve months.
            inspections.ShouldContain(x => PumpingUnitRules.Worst(x.Grades) == PartGrade.Fair);
            inspections.ShouldContain(x => PumpingUnitRules.Worst(x.Grades) == PartGrade.Poor);
            inspections.Count(x => PumpingUnitRules.Worst(x.Grades) == PartGrade.Good).ShouldBeGreaterThan(inspections.Count / 2);
            var overdue = units.Count(x => PumpingUnitRules.DaysOverdue(PumpingUnitRules.Due(x.SetOn, null, byUnit[x.Id].Select(i => (DateOnly?)i.Date).Max(), 12), Today) != null);
            overdue.ShouldBeInRange(1, units.Count / 2);

            // A second press is refused and adds nothing.
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddPumpingUnitsAsync())).Code.ShouldBe("WellStrap:DemoData:PumpingUnitsAlreadyLoaded");
            (await GetRequiredService<IRepository<PumpingUnit, Guid>>().CountAsync()).ShouldBe(units.Count);
        });
    }

    [Fact]
    public async Task With_no_demo_wells_it_is_refused()
    {
        var tenant = await NewTenantAsync("demo-units-none");
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddPumpingUnits.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddPumpingUnitsAsync())).Code.ShouldBe("WellStrap:DemoData:NoDemoWells");
            (await GetRequiredService<IRepository<PumpingUnit, Guid>>().CountAsync()).ShouldBe(0);
        });
    }
}
