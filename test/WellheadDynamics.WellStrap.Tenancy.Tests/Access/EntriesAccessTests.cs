using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Access;

/// <summary>
/// Gauging, equipment, well tests and injection for a user limited to one foreman. Their well flows to
/// battery A, which another foreman's well also flows to; battery B is someone else's altogether.
/// </summary>
public class EntriesAccessTests : AccessTestBase
{
    private sealed record Field(
        Basics B, Guid User, Well Mine, Completion MineC, Well Foreign, Completion ForeignC, Well Outside, Completion OutsideC,
        Completion MyInjector, Completion TheirInjector, TankDto TankA, TankDto TankB, MeterDto MeterB);

    private async Task<Field> SeedAsync()
    {
        var b = await SeedBasicsAsync();
        var theirs = new AssignmentValues(b.Active, b.Oil, b.Rod, b.BatteryId, ForemanId: b.Foreman2Id, RouteId: b.Route2Id);
        var (mine, mineC) = await AddWellAsync(b, "1");
        var (foreign, foreignC) = await AddWellAsync(b, "2", theirs);
        var (outside, outsideC) = await AddWellAsync(b, "3", theirs with { BatteryId = b.Battery2Id });
        var (_, myInjector) = await AddWellAsync(b, "10", new AssignmentValues(b.Active, b.Injection, ForemanId: b.ForemanId));
        var (_, theirInjector) = await AddWellAsync(b, "11", new AssignmentValues(b.Active, b.Injection, ForemanId: b.Foreman2Id));
        var tankA = await AddTankAsync(b.BatteryId, "A1");
        var tankB = await AddTankAsync(b.Battery2Id, "B1");
        var meterB = await AddMeterAsync(b.Battery2Id, "B gas");
        var user = Guid.NewGuid();
        await LimitAsync(user, (AccessKind.Foreman, b.ForemanId));
        return new Field(b, user, mine, mineC, foreign, foreignC, outside, outsideC, myInjector, theirInjector, tankA, tankB, meterB);
    }

    private static async Task NotFound(Func<Task> call) => await Should.ThrowAsync<EntityNotFoundException>(call);

    [Fact]
    public async Task Battery_lists_show_only_their_batteries()
    {
        var tenant = await NewTenantAsync("ea-lists");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            (await Gauging.GetBatteriesAsync(new GetGaugingBatteriesInput { Date = Today })).Items.Count.ShouldBe(2);
            (await TestsApp.GetBatteriesAsync()).Items.Count.ShouldBe(2);

            await AsUserAsync(f.User, async () =>
            {
                (await Gauging.GetBatteriesAsync(new GetGaugingBatteriesInput { Date = Today })).Items.Select(x => x.Id).ShouldBe(new[] { f.B.BatteryId });
                var tests = (await TestsApp.GetBatteriesAsync()).Items;
                tests.Select(x => x.Id).ShouldBe(new[] { f.B.BatteryId });
                // The battery is theirs whole: both wells on it count.
                tests[0].WellCount.ShouldBe(2);
            });

            var nobody = Guid.NewGuid();
            await LimitAsync(nobody);
            await AsUserAsync(nobody, async () =>
            {
                (await Gauging.GetBatteriesAsync(new GetGaugingBatteriesInput { Date = Today })).Items.ShouldBeEmpty();
                (await TestsApp.GetBatteriesAsync()).Items.ShouldBeEmpty();
            });
        });
    }

    [Fact]
    public async Task A_battery_they_can_see_is_theirs_whole_and_one_they_cannot_is_not_found()
    {
        var tenant = await NewTenantAsync("ea-battery");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var a = f.B.BatteryId;
            var b = f.B.Battery2Id;
            await AsUserAsync(f.User, async () =>
            {
                // Battery A: gauging, equipment and the test sheet, with the other foreman's well on it.
                await SaveAsync(a, 1, x => x.Gauges.Add(new SaveGaugeDto { TankId = f.TankA.Id, Height = 60 }));
                (await SheetAsync(a, 1)).Tanks.Count.ShouldBe(1);
                (await Equipment.GetAsync(a)).Tanks.Count.ShouldBe(1);
                await Equipment.UpdateTankAsync(a, f.TankA.Id, new SaveTankDto { Name = "A1", Product = TankProduct.Oil, BarrelsPerInch = 1.7m, NominalCapacity = 500 });

                var sheet = await TestsApp.GetSheetAsync(a, new GetSheetInput { Date = Day(1) });
                var rows = sheet.Rows.ToDictionary(x => x.CompletionId);
                rows.Keys.OrderBy(x => x).ShouldBe(new[] { f.MineC.Id, f.ForeignC.Id }.OrderBy(x => x));
                // Their own well links to its pages; the other one is only named.
                rows[f.MineC.Id].WellId.ShouldBe(f.Mine.Id);
                rows[f.ForeignC.Id].WellId.ShouldBeNull();
                rows[f.ForeignC.Id].Name.ShouldNotBeNullOrWhiteSpace();
                // The sheet is the battery's: a test for the other well is saved from it.
                var saved = await TestsApp.SaveSheetAsync(a, new SaveTestSheetDto
                {
                    Date = Day(1), Version = sheet.Version,
                    Rows = new List<SaveTestRowDto> { new() { CompletionId = f.ForeignC.Id, Date = Day(1), Oil = 7 } }
                });
                saved.Rows.Single(x => x.CompletionId == f.ForeignC.Id).Test.ShouldNotBeNull();

                // Battery B, by every way in.
                await NotFound(() => SheetAsync(b, 1));
                await NotFound(() => SaveAsync(b, 1, x => x.Gauges.Add(new SaveGaugeDto { TankId = f.TankB.Id, Height = 60 })));
                await NotFound(() => Gauging.CloseAsync(b, new CloseDto { ClosedThrough = Day(2) }));
                await NotFound(() => Gauging.RecalculateAsync(b));
                await NotFound(() => Equipment.GetAsync(b));
                await NotFound(() => Equipment.CreateTankAsync(b, new SaveTankDto { Name = "X", Product = TankProduct.Oil, BarrelsPerInch = 1, NominalCapacity = 100 }));
                await NotFound(() => Equipment.UpdateTankAsync(b, f.TankB.Id, new SaveTankDto { Name = "X", Product = TankProduct.Oil, BarrelsPerInch = 1, NominalCapacity = 100 }));
                await NotFound(() => Equipment.DeleteTankAsync(b, f.TankB.Id));
                await NotFound(() => Equipment.SaveStrapTableAsync(b, f.TankB.Id, new SaveStrapTableDto()));
                await NotFound(() => Equipment.DeleteStrapTableAsync(b, Guid.NewGuid()));
                await NotFound(() => Equipment.CreateMeterAsync(b, new SaveMeterDto { Name = "X" }));
                await NotFound(() => Equipment.UpdateMeterAsync(b, f.MeterB.Id, new SaveMeterDto { Name = "X" }));
                await NotFound(() => Equipment.DeleteMeterAsync(b, f.MeterB.Id));
                await NotFound(() => TestsApp.GetSheetAsync(b, new GetSheetInput { Date = Day(1) }));
                await NotFound(() => TestsApp.SaveSheetAsync(b, new SaveTestSheetDto { Date = Day(1), Version = "x", Rows = new List<SaveTestRowDto>() }));

                // B's tank and meter passed with A's id are no way in either.
                (await Should.ThrowAsync<Exception>(() => Equipment.DeleteTankAsync(a, f.TankB.Id))).ShouldNotBeNull();
                (await Should.ThrowAsync<Exception>(() => Equipment.DeleteMeterAsync(a, f.MeterB.Id))).ShouldNotBeNull();
                (await Should.ThrowAsync<Exception>(() => SaveAsync(a, 1, x => x.Gauges.Add(new SaveGaugeDto { TankId = f.TankB.Id, Height = 60 })))).ShouldNotBeNull();
            });

            // Battery B is untouched, and someone unlimited still opens it.
            (await Equipment.GetAsync(b)).Tanks.Single().Name.ShouldBe("B1");
            (await Equipment.GetAsync(b)).Meters.Single().Name.ShouldBe("B gas");
            (await SheetAsync(b, 1)).Tanks.Count.ShouldBe(1);
        });
    }

    [Fact]
    public async Task A_wells_tests_and_injection_need_the_well()
    {
        var tenant = await NewTenantAsync("ea-well");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            await TestAsync(f.OutsideC, 3, 10);
            await TestAsync(f.ForeignC, 3, 10);
            await InjectAsync(f.TheirInjector, 3, 100);
            await AsUserAsync(f.User, async () =>
            {
                (await TestsApp.GetForWellAsync(f.Mine.Id)).ShouldNotBeNull();
                await TestsApp.SaveAsync(f.MineC.Id, new SaveWellTestDto { Date = Day(2), Oil = 5 });
                await TestsApp.DeleteAsync(f.MineC.Id, new DeleteEntryInput { Date = Day(2) });
                (await InjectionApp.GetForWellAsync(f.MyInjector.WellId)).ShouldNotBeNull();
                await InjectionApp.SaveAsync(f.MyInjector.Id, new SaveInjectionReadingDto { Date = Day(2), Reading = 50 });
                await InjectionApp.DeleteAsync(f.MyInjector.Id, new DeleteInjectionInput { Date = Day(2), Product = InjectionProduct.Water });

                // Not theirs: neither the well on another battery nor the one that shares their battery.
                foreach (var (well, completion) in new[] { (f.Outside.Id, f.OutsideC.Id), (f.Foreign.Id, f.ForeignC.Id) })
                {
                    await NotFound(() => TestsApp.GetForWellAsync(well));
                    await NotFound(() => TestsApp.SaveAsync(completion, new SaveWellTestDto { Date = Day(2), Oil = 5 }));
                    await NotFound(() => TestsApp.DeleteAsync(completion, new DeleteEntryInput { Date = Day(3) }));
                }

                await NotFound(() => InjectionApp.GetForWellAsync(f.TheirInjector.WellId));
                await NotFound(() => InjectionApp.SaveAsync(f.TheirInjector.Id, new SaveInjectionReadingDto { Date = Day(2), Reading = 150 }));
                await NotFound(() => InjectionApp.DeleteAsync(f.TheirInjector.Id, new DeleteInjectionInput { Date = Day(3), Product = InjectionProduct.Water }));
                await NotFound(() => TestsApp.SaveAsync(Guid.NewGuid(), new SaveWellTestDto { Date = Day(2), Oil = 5 }));
            });

            (await TestsApp.GetForWellAsync(f.Outside.Id)).Tests.Count.ShouldBe(1);
            (await TestsApp.GetForWellAsync(f.Foreign.Id)).Tests.Count.ShouldBe(1);
            (await InjectedAsync(f.TheirInjector, 3)).ShouldNotBeNull();
        });
    }

    [Fact]
    public async Task The_injection_sheet_lists_and_saves_only_their_wells()
    {
        var tenant = await NewTenantAsync("ea-inj");
        var f = default(Field)!;
        var version = "";
        await InTenantAsync(tenant, async () =>
        {
            f = await SeedAsync();
            (await InjectionApp.GetSheetAsync(new GetInjectionSheetInput { Date = Day(1) })).Rows.Select(x => x.CompletionId).Distinct().Count().ShouldBe(2);
            await AsUserAsync(f.User, async () =>
            {
                var sheet = await InjectionApp.GetSheetAsync(new GetInjectionSheetInput { Date = Day(1) });
                sheet.Rows.Select(x => x.CompletionId).Distinct().ShouldBe(new[] { f.MyInjector.Id });
                version = sheet.Version;
            });
        });

        // A sheet with someone else's well slipped in is refused whole.
        await Should.ThrowAsync<EntityNotFoundException>(() => AsARequestAsync(tenant, () => AsUserAsync(f.User, () =>
            InjectionApp.SaveSheetAsync(new SaveInjectionSheetDto
            {
                Date = Day(1), Version = version,
                Rows = new List<SaveInjectionRowDto>
                {
                    new() { CompletionId = f.MyInjector.Id, Date = Day(1), Reading = 10 },
                    new() { CompletionId = f.TheirInjector.Id, Date = Day(1), Reading = 20 }
                }
            }))));

        await InTenantAsync(tenant, async () =>
        {
            (await InjectedAsync(f.MyInjector, 1)).ShouldBeNull();
            (await InjectedAsync(f.TheirInjector, 1)).ShouldBeNull();
            await AsUserAsync(f.User, async () =>
            {
                var saved = await InjectionApp.SaveSheetAsync(new SaveInjectionSheetDto
                {
                    Date = Day(1), Version = version,
                    Rows = new List<SaveInjectionRowDto> { new() { CompletionId = f.MyInjector.Id, Date = Day(1), Reading = 10 } }
                });
                saved.Rows.Select(x => x.CompletionId).Distinct().ShouldBe(new[] { f.MyInjector.Id });
            });
        });
    }
}
