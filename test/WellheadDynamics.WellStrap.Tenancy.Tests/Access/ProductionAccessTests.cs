using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Access;

/// <summary>Production, and the lease and battery pickers, for a user limited to one foreman.</summary>
public class ProductionAccessTests : AccessTestBase
{
    private IProductionAppService Production => GetRequiredService<IProductionAppService>();
    private ILeasesAppService Leases => GetRequiredService<ILeasesAppService>();
    private IBatteriesAppService Batteries => GetRequiredService<IBatteriesAppService>();

    private static string ThisMonth => $"{Day(1).Year:0000}-{Day(1).Month:00}";

    private sealed record Field(Basics B, Guid User, Well Mine, Completion MineC, Well Foreign, Completion ForeignC, Well Outside, Completion OutsideC);

    /// <summary>
    /// Their well and another foreman's both flow to battery A, which made 40 yesterday; a third well, on the
    /// other lease, flows to battery B, which made 9.
    /// </summary>
    private async Task<Field> SeedAsync()
    {
        var b = await SeedBasicsAsync();
        var theirs = new AssignmentValues(b.Active, b.Oil, b.Rod, b.BatteryId, ForemanId: b.Foreman2Id, RouteId: b.Route2Id);
        var (mine, mineC) = await AddWellAsync(b, "1");
        var (foreign, foreignC) = await AddWellAsync(b, "2", theirs);
        var (outside, outsideC) = await AddWellAsync(b, "3", theirs with { BatteryId = b.Battery2Id }, leaseId: b.Lease2Id);
        await TestAsync(mineC, 10, 10);
        await TestAsync(foreignC, 10, 30);
        await TestAsync(outsideC, 10, 5);
        await DirectAsync(b.BatteryId, 1, 40, 0, 0);
        await DirectAsync(b.Battery2Id, 1, 9, 0, 0);
        var user = Guid.NewGuid();
        await LimitAsync(user, (AccessKind.Foreman, b.ForemanId));
        return new Field(b, user, mine, mineC, foreign, foreignC, outside, outsideC);
    }

    [Fact]
    public async Task The_month_and_a_batterys_month_stay_inside_their_access()
    {
        var tenant = await NewTenantAsync("pa-month");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var month = new GetMonthInput { Month = ThisMonth };
            (await Production.GetMonthAsync(month)).Batteries.Count.ShouldBe(2);

            await AsUserAsync(f.User, async () =>
            {
                var list = await Production.GetMonthAsync(month);
                list.Batteries.Select(x => x.Id).ShouldBe(new[] { f.B.BatteryId });
                list.Batteries.Sum(x => x.Oil).ShouldBe(40m);

                // Battery A whole: both wells, the other foreman's named without a way to open it.
                var a = await Production.GetBatteryMonthAsync(f.B.BatteryId, month);
                var wells = a.Wells.ToDictionary(x => x.CompletionId);
                wells.Count.ShouldBe(2);
                wells[f.MineC.Id].WellId.ShouldBe(f.Mine.Id);
                wells[f.ForeignC.Id].WellId.ShouldBeNull();
                wells[f.ForeignC.Id].Name.ShouldNotBeNullOrWhiteSpace();
                wells.Values.Sum(x => x.Days.Sum(d => d.Oil ?? 0)).ShouldBe(40m);
                await Production.RecalculateAsync(f.B.BatteryId, new RecalculateInput { Month = ThisMonth });

                await Should.ThrowAsync<EntityNotFoundException>(() => Production.GetBatteryMonthAsync(f.B.Battery2Id, month));
                await Should.ThrowAsync<EntityNotFoundException>(() => Production.RecalculateAsync(f.B.Battery2Id, new RecalculateInput { Month = ThisMonth }));

                // A well's own production needs the well.
                (await Production.GetForWellAsync(f.Mine.Id)).Months.ShouldNotBeEmpty();
                (await Production.GetWellMonthAsync(f.Mine.Id, month)).Items.ShouldNotBeEmpty();
                foreach (var well in new[] { f.Foreign.Id, f.Outside.Id })
                {
                    await Should.ThrowAsync<EntityNotFoundException>(() => Production.GetForWellAsync(well));
                    await Should.ThrowAsync<EntityNotFoundException>(() => Production.GetWellMonthAsync(well, month));
                }
            });

            var nobody = Guid.NewGuid();
            await LimitAsync(nobody);
            (await AsUserAsync(nobody, () => Production.GetMonthAsync(month))).Batteries.ShouldBeEmpty();
            (await Production.GetBatteryMonthAsync(f.B.Battery2Id, month)).Wells.Single().WellId.ShouldBe(f.Outside.Id);
        });
    }

    [Fact]
    public async Task Lease_and_battery_pickers_show_what_they_can_reach_unless_they_hold_setup()
    {
        var tenant = await NewTenantAsync("pa-pick");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var byLease = Guid.NewGuid();
            await LimitAsync(byLease, (AccessKind.Lease, f.B.Lease2Id));

            // Holding Setup, the lists are whole even for someone limited.
            await AsUserAsync(f.User, async () =>
            {
                (await Leases.GetListAsync()).Items.Count.ShouldBe(2);
                (await Batteries.GetListAsync()).Items.Count.ShouldBe(2);
            });

            using (Permissions.Deny(WellStrapPermissions.Setup))
            {
                await AsUserAsync(f.User, async () =>
                {
                    var leases = (await Leases.GetListAsync()).Items;
                    leases.Select(x => x.Id).ShouldBe(new[] { f.B.LeaseId });
                    // The lease has two wells; one is theirs.
                    leases[0].WellCount.ShouldBe(1);
                    (await Leases.GetAsync(f.B.LeaseId)).WellCount.ShouldBe(1);
                    await Should.ThrowAsync<EntityNotFoundException>(() => Leases.GetAsync(f.B.Lease2Id));

                    (await Batteries.GetListAsync()).Items.Select(x => x.Id).ShouldBe(new[] { f.B.BatteryId });
                    (await Batteries.GetAsync(f.B.BatteryId)).Id.ShouldBe(f.B.BatteryId);
                    await Should.ThrowAsync<EntityNotFoundException>(() => Batteries.GetAsync(f.B.Battery2Id));
                });

                // A lease assigned to someone is theirs to pick, wells or no wells.
                await AsUserAsync(byLease, async () =>
                    (await Leases.GetListAsync()).Items.Select(x => (x.Id, x.WellCount)).ShouldBe(new[] { (f.B.Lease2Id, 1) }));

                // Someone unlimited without Setup still sees every lease and battery.
                (await Leases.GetListAsync()).Items.Select(x => x.WellCount).OrderBy(x => x).ShouldBe(new[] { 1, 2 });
                (await Batteries.GetListAsync()).Items.Count.ShouldBe(2);
            }
        });
    }
}
