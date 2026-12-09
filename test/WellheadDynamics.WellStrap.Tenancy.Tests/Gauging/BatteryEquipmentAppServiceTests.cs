using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Tenants;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Gauging;

public class BatteryEquipmentAppServiceTests : GaugingTestBase
{
    private IListsAppService Lists => GetRequiredService<IListsAppService>();

    [Fact]
    public async Task A_tank_is_created_read_changed_and_deleted()
    {
        var tenant = await NewTenantAsync("equip-tank");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var tank = await AddTankAsync(b.BatteryId, "1");
            tank.Product.ShouldBe(TankProduct.Oil);
            tank.BarrelsPerInch.ShouldBe(1.67m);
            tank.NominalCapacity.ShouldBe(500);
            tank.IsActive.ShouldBeTrue();

            var changed = await Equipment.UpdateTankAsync(b.BatteryId, tank.Id, new SaveTankDto
            {
                Name = "Water", Product = TankProduct.Water, BarrelsPerInch = 1.17m, NominalCapacity = 210,
                IsActive = false, SortOrder = 30, Comments = "Fiberglass"
            });
            var read = (await Equipment.GetAsync(b.BatteryId)).Tanks.Single();
            read.ShouldBeEquivalentTo(changed.Tanks.Single());
            read.Name.ShouldBe("Water");
            read.Product.ShouldBe(TankProduct.Water);
            read.BarrelsPerInch.ShouldBe(1.17m);
            read.NominalCapacity.ShouldBe(210);
            read.IsActive.ShouldBeFalse();
            read.Comments.ShouldBe("Fiberglass");

            (await Equipment.DeleteTankAsync(b.BatteryId, tank.Id)).Tanks.ShouldBeEmpty();
            (await Equipment.GetAsync(b.BatteryId)).Tanks.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Tanks_and_meters_come_back_in_their_sort_order()
    {
        var tenant = await NewTenantAsync("equip-order");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await Equipment.CreateTankAsync(b.BatteryId, new SaveTankDto { Name = "Water", Product = TankProduct.Water, BarrelsPerInch = 1, SortOrder = 20 });
            await Equipment.CreateTankAsync(b.BatteryId, new SaveTankDto { Name = "2", BarrelsPerInch = 1, SortOrder = 10 });
            var result = await Equipment.CreateTankAsync(b.BatteryId, new SaveTankDto { Name = "1", BarrelsPerInch = 1, SortOrder = 10 });
            result.Tanks.Select(x => x.Name).ShouldBe(new[] { "1", "2", "Water" });
        });
    }

    [Fact]
    public async Task Two_tanks_of_a_battery_cannot_share_a_name_but_two_batteries_can()
    {
        var tenant = await NewTenantAsync("equip-names");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var first = await AddTankAsync(b.BatteryId, "1");
            await AddTankAsync(b.Battery2Id, "1");
            var second = await AddTankAsync(b.BatteryId, "2");

            (await Should.ThrowAsync<BusinessException>(() => AddTankAsync(b.BatteryId, " 1 ")))
                .Code.ShouldBe("WellStrap:Gauging:TankNameInUse");
            (await Should.ThrowAsync<BusinessException>(() => Equipment.UpdateTankAsync(
                    b.BatteryId, second.Id, new SaveTankDto { Name = "1", BarrelsPerInch = 1.67m })))
                .Code.ShouldBe("WellStrap:Gauging:TankNameInUse");

            // Saving a tank under its own name is not a clash, and a deleted tank frees its name.
            await Equipment.UpdateTankAsync(b.BatteryId, first.Id, new SaveTankDto { Name = "1", BarrelsPerInch = 1.7m });
            await Equipment.DeleteTankAsync(b.BatteryId, first.Id);
            await AddTankAsync(b.BatteryId, "1");

            await AddMeterAsync(b.BatteryId, "Gas sales");
            await AddMeterAsync(b.Battery2Id, "Gas sales");
            (await Should.ThrowAsync<BusinessException>(() => AddMeterAsync(b.BatteryId, "gas sales")))
                .Code.ShouldBe("WellStrap:Gauging:MeterNameInUse");
        });
    }

    [Fact]
    public async Task A_bad_factor_is_refused_through_the_service()
    {
        var tenant = await NewTenantAsync("equip-factor");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            (await Should.ThrowAsync<BusinessException>(() => AddTankAsync(b.BatteryId, "1", barrelsPerInch: 0)))
                .Code.ShouldBe("WellStrap:Gauging:InvalidFactor");
            (await Equipment.GetAsync(b.BatteryId)).Tanks.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task A_strap_table_is_saved_replaced_by_date_and_deleted()
    {
        var tenant = await NewTenantAsync("equip-strap");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var tank = await AddTankAsync(b.BatteryId, "1");
            var january = new DateOnly(2026, 1, 1);
            var october = new DateOnly(2026, 10, 24);

            await Equipment.SaveStrapTableAsync(b.BatteryId, tank.Id, Strap(january, (12, 19.8m, 1.65m), (48, 79.6m, 1.66m)));
            await Equipment.SaveStrapTableAsync(b.BatteryId, tank.Id, Strap(october, (12, 20, 1.67m)));

            // The same date again replaces that table's rows; it does not add a third table.
            var result = await Equipment.SaveStrapTableAsync(
                b.BatteryId, tank.Id, Strap(january, (12, 19.9m, 1.66m), (48, 79.7m, 1.66m), (96, 159.9m, 1.67m)));
            var tables = result.Tanks.Single().StrapTables;
            tables.Select(x => x.EffectiveDate).ShouldBe(new[] { january, october });
            tables[0].Rows.Select(x => (x.Height, x.Barrels, x.BarrelsPerInch))
                .ShouldBe(new[] { (12m, 19.9m, 1.66m), (48m, 79.7m, 1.66m), (96m, 159.9m, 1.67m) });
            (await Equipment.GetAsync(b.BatteryId)).Tanks.Single().StrapTables[0].Rows.Count.ShouldBe(3);

            (await Should.ThrowAsync<BusinessException>(() =>
                    Equipment.SaveStrapTableAsync(b.BatteryId, tank.Id, Strap(october, (48, 80, 1.66m), (12, 20, 1.65m)))))
                .Code.ShouldBe("WellStrap:Gauging:StrapRowsOutOfOrder");
            (await Equipment.GetAsync(b.BatteryId)).Tanks.Single().StrapTables[1].Rows.Count.ShouldBe(1);

            var after = await Equipment.DeleteStrapTableAsync(b.BatteryId, tables[0].Id);
            after.Tanks.Single().StrapTables.Single().EffectiveDate.ShouldBe(october);
        });
    }

    [Fact]
    public async Task Deleting_a_tank_deletes_its_strap_tables()
    {
        var tenant = await NewTenantAsync("equip-strapdel");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var tank = await AddTankAsync(b.BatteryId, "1");
            await Equipment.SaveStrapTableAsync(b.BatteryId, tank.Id, Strap(new DateOnly(2026, 1, 1), (12, 20, 1.67m)));
            await Equipment.DeleteTankAsync(b.BatteryId, tank.Id);

            var again = await AddTankAsync(b.BatteryId, "1");
            again.StrapTables.ShouldBeEmpty();
            (await GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<StrapTable, Guid>>().GetCountAsync()).ShouldBe(0);
        });
    }

    [Fact]
    public async Task A_meter_is_created_read_changed_and_deleted()
    {
        var tenant = await NewTenantAsync("equip-meter");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var orifice = await Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.MeterType, Name = "Orifice" });
            var meter = await AddMeterAsync(b.BatteryId, "Gas sales");
            meter.Product.ShouldBe(MeterProduct.Gas);
            meter.Counts.ShouldBe(MeterCounts.Counted);
            meter.MeterTypeId.ShouldBeNull();

            await Equipment.UpdateMeterAsync(b.BatteryId, meter.Id, new SaveMeterDto
            {
                Name = "Lease use", Product = MeterProduct.Gas, Counts = MeterCounts.NotCounted, MeterTypeId = orifice.Id,
                SortOrder = 5, Comments = "Behind the heater"
            });
            var read = (await Equipment.GetAsync(b.BatteryId)).Meters.Single();
            read.Name.ShouldBe("Lease use");
            read.Counts.ShouldBe(MeterCounts.NotCounted);
            read.MeterTypeId.ShouldBe(orifice.Id);
            read.MeterTypeName.ShouldBe("Orifice");
            read.Comments.ShouldBe("Behind the heater");

            // A type in use cannot be deleted from its list.
            (await Should.ThrowAsync<BusinessException>(() => Lists.DeleteItemAsync(orifice.Id)))
                .Code.ShouldBe("WellStrap:Lists:InUse");

            (await Equipment.DeleteMeterAsync(b.BatteryId, meter.Id)).Meters.ShouldBeEmpty();
            await Lists.DeleteItemAsync(orifice.Id);
        });
    }

    [Fact]
    public async Task A_meter_type_must_come_from_the_meter_type_list()
    {
        var tenant = await NewTenantAsync("equip-metertype");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            (await Should.ThrowAsync<BusinessException>(() => Equipment.CreateMeterAsync(b.BatteryId, new SaveMeterDto
                {
                    Name = "Gas sales", Product = MeterProduct.Gas, Counts = MeterCounts.Counted, MeterTypeId = b.RouteId
                })))
                .Code.ShouldBe("WellStrap:Gauging:UnknownReference");
        });
    }

    [Fact]
    public async Task A_tank_of_another_battery_is_refused()
    {
        var tenant = await NewTenantAsync("equip-other");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var tank = await AddTankAsync(b.BatteryId, "1");
            var meter = await AddMeterAsync(b.BatteryId, "Gas sales");
            var table = (await Equipment.SaveStrapTableAsync(b.BatteryId, tank.Id, Strap(new DateOnly(2026, 1, 1), (12, 20, 1.67m))))
                .Tanks.Single().StrapTables.Single();
            var save = new SaveTankDto { Name = "9", BarrelsPerInch = 1 };

            foreach (var call in new Func<Task>[]
                     {
                         () => Equipment.UpdateTankAsync(b.Battery2Id, tank.Id, save),
                         () => Equipment.DeleteTankAsync(b.Battery2Id, tank.Id),
                         () => Equipment.SaveStrapTableAsync(b.Battery2Id, tank.Id, Strap(new DateOnly(2026, 2, 1), (12, 20, 1.67m))),
                         () => Equipment.DeleteStrapTableAsync(b.Battery2Id, table.Id),
                         () => Equipment.UpdateMeterAsync(b.Battery2Id, meter.Id, new SaveMeterDto { Name = "9" }),
                         () => Equipment.DeleteMeterAsync(b.Battery2Id, meter.Id)
                     })
            {
                (await Should.ThrowAsync<BusinessException>(call)).Code.ShouldBe("WellStrap:Gauging:NotInThisBattery");
            }

            var read = await Equipment.GetAsync(b.BatteryId);
            read.Tanks.Single().Name.ShouldBe("1");
            read.Tanks.Single().StrapTables.Count.ShouldBe(1);
            read.Meters.Single().Name.ShouldBe("Gas sales");
        });
    }

    [Fact]
    public async Task A_battery_keeps_its_route_location_and_comments()
    {
        var tenant = await NewTenantAsync("equip-battery");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var batteries = GetRequiredService<IBatteriesAppService>();
            var saved = await batteries.UpdateAsync(b.BatteryId, new SaveBatteryDto
            {
                OperatorId = b.OperatorId, Name = "Arroyo Central", RouteId = b.RouteId,
                Latitude = 32.5m, Longitude = -103.25m, Comments = "Gate code at the office"
            });
            saved.RouteName.ShouldBe("Route A");

            var read = await Equipment.GetAsync(b.BatteryId);
            read.Name.ShouldBe("Arroyo Central");
            read.OperatorName.ShouldBe("Juniper Basin Oil");
            read.RouteId.ShouldBe(b.RouteId);
            read.RouteName.ShouldBe("Route A");
            read.Latitude.ShouldBe(32.5m);
            read.Longitude.ShouldBe(-103.25m);
            read.Comments.ShouldBe("Gate code at the office");
            read.ClosedThrough.ShouldBeNull();

            // A route in use by a battery cannot be deleted; a foreman is not a route.
            (await Should.ThrowAsync<BusinessException>(() => Lists.DeleteItemAsync(b.RouteId)))
                .Code.ShouldBe("WellStrap:Lists:InUse");
            (await Should.ThrowAsync<BusinessException>(() => batteries.UpdateAsync(b.BatteryId, new SaveBatteryDto
                {
                    OperatorId = b.OperatorId, Name = "Arroyo Central", RouteId = b.ForemanId
                })))
                .Code.ShouldBe("WellStrap:Gauging:UnknownReference");
            (await Should.ThrowAsync<BusinessException>(() => batteries.UpdateAsync(b.BatteryId, new SaveBatteryDto
                {
                    OperatorId = b.OperatorId, Name = "Arroyo Central", Latitude = 32.5m
                })))
                .Code.ShouldBe("WellStrap:Wells:CoordinatesIncomplete");
        });
    }

    [Fact]
    public async Task A_battery_with_tanks_meters_or_entries_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("equip-batterydelete");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var batteries = GetRequiredService<IBatteriesAppService>();
            var operatorId = b.OperatorId;
            async Task<Guid> NewAsync(string name) => (await batteries.CreateAsync(new SaveBatteryDto { OperatorId = operatorId, Name = name })).Id;
            async Task RefusedAsync(Guid id) =>
                (await Should.ThrowAsync<BusinessException>(() => batteries.DeleteAsync(id))).Code.ShouldBe("WellStrap:Batteries:InUse");

            var withTank = await NewAsync("With a tank");
            var tank = await AddTankAsync(withTank, "1");
            await RefusedAsync(withTank);

            var withMeter = await NewAsync("With a meter");
            await AddMeterAsync(withMeter, "Gas sales");
            await RefusedAsync(withMeter);

            var withDirect = await NewAsync("With a direct entry");
            await DirectAsync(withDirect, 1, 5, 0, 0);
            await RefusedAsync(withDirect);

            // Once its equipment and entries are gone, so can the battery be.
            await Equipment.DeleteTankAsync(withTank, tank.Id);
            await batteries.DeleteAsync(withTank);
            await Entries.RemoveDirectAsync(await BatteryAsync(withDirect), Day(1), true);
            await Calculator.BatteryDayChangedAsync(withDirect, Day(1));
            await batteries.DeleteAsync(withDirect);
            (await batteries.GetListAsync(true)).Items.Select(x => x.Name).ShouldNotContain("With a tank");
        });
    }

    [Fact]
    public async Task A_new_tenant_gets_the_run_ticket_dispositions()
    {
        var tenant = await NewTenantAsync("equip-lists");
        await InTenantAsync(tenant, async () =>
        {
            (await Lists.GetItemsAsync(ListKind.RunTicketDisposition)).Items.Select(x => x.Name)
                .ShouldBe(new[] { "Sale", "Transfer", "Skim", "Disposal", "Other" });
            (await Lists.GetItemsAsync(ListKind.MeterType)).Items.ShouldBeEmpty();
            (await Lists.GetItemsAsync(ListKind.PurchaserTransporter)).Items.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Equipment_changes_need_the_setup_permission()
    {
        var tenant = await NewTenantAsync("equip-perm");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var tank = await AddTankAsync(b.BatteryId, "1");
            var meter = await AddMeterAsync(b.BatteryId, "Gas sales");
            using (Permissions.Deny(WellStrapPermissions.Setup))
            {
                foreach (var call in new Func<Task>[]
                         {
                             () => AddTankAsync(b.BatteryId, "2"),
                             () => Equipment.UpdateTankAsync(b.BatteryId, tank.Id, new SaveTankDto { Name = "9", BarrelsPerInch = 1 }),
                             () => Equipment.DeleteTankAsync(b.BatteryId, tank.Id),
                             () => Equipment.SaveStrapTableAsync(b.BatteryId, tank.Id, Strap(new DateOnly(2026, 1, 1), (12, 20, 1.67m))),
                             () => Equipment.DeleteStrapTableAsync(b.BatteryId, Guid.NewGuid()),
                             () => AddMeterAsync(b.BatteryId, "Oil"),
                             () => Equipment.UpdateMeterAsync(b.BatteryId, meter.Id, new SaveMeterDto { Name = "9" }),
                             () => Equipment.DeleteMeterAsync(b.BatteryId, meter.Id)
                         })
                {
                    await Should.ThrowAsync<AbpAuthorizationException>(call);
                }

                var read = await Equipment.GetAsync(b.BatteryId);
                read.Tanks.Single().Name.ShouldBe("1");
                read.Meters.Single().Name.ShouldBe("Gas sales");
            }
        });
    }

    [Theory]
    [InlineData(TenantTier.Shared)]
    [InlineData(TenantTier.Dedicated)]
    public async Task Equipment_is_not_visible_from_another_tenant(TenantTier tier)
    {
        var one = await NewTenantAsync($"equip-iso-one-{tier}".ToLowerInvariant(), tier);
        var two = await NewTenantAsync($"equip-iso-two-{tier}".ToLowerInvariant(), tier);
        Guid batteryId = default, tankId = default;
        await InTenantAsync(one, async () =>
        {
            var b = await SeedBasicsAsync();
            batteryId = b.BatteryId;
            tankId = (await AddTankAsync(b.BatteryId, "1")).Id;
            await AddMeterAsync(b.BatteryId, "Gas sales");
        });
        await InTenantAsync(two, async () =>
        {
            var b = await SeedBasicsAsync();
            (await Equipment.GetAsync(b.BatteryId)).Tanks.ShouldBeEmpty();
            await Should.ThrowAsync<EntityNotFoundException>(() => Equipment.GetAsync(batteryId));
            await Should.ThrowAsync<EntityNotFoundException>(() =>
                Equipment.UpdateTankAsync(b.BatteryId, tankId, new SaveTankDto { Name = "9", BarrelsPerInch = 1 }));
        });
        await InTenantAsync(one, async () => (await Equipment.GetAsync(batteryId)).Tanks.Single().Name.ShouldBe("1"));
    }

    private static SaveStrapTableDto Strap(DateOnly date, params (decimal Height, decimal Barrels, decimal PerInch)[] rows) => new()
    {
        EffectiveDate = date,
        Rows = rows.Select(x => new StrapRowDto { Height = x.Height, Barrels = x.Barrels, BarrelsPerInch = x.PerInch }).ToList()
    };
}
