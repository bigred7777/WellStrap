using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Regulatory;
using WellheadDynamics.WellStrap.Tenancy.Access;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Regulatory;

public class DispositionCodesTests : AccessTestBase
{
    private IDispositionCodesAppService Codes => GetRequiredService<IDispositionCodesAppService>();
    private IListsAppService Lists => GetRequiredService<IListsAppService>();

    private static async Task RefusedAsync(string code, Func<Task> action) =>
        (await Should.ThrowAsync<BusinessException>(action)).Code.ShouldBe($"WellStrap:Regulatory:{code}");

    private async Task<Guid> CodeAsync(DispositionProduct product, string code) =>
        (await Codes.GetListAsync()).Items.Single(x => x.Product == product && x.Code == code).Id;

    [Fact]
    public async Task A_new_tenant_has_the_common_codes_with_one_taking_direct_entry_for_each_product()
    {
        var tenant = await NewTenantAsync("reg-codes");
        await InTenantAsync(tenant, async () =>
        {
            var codes = (await Codes.GetListAsync()).Items;
            codes.Where(x => x.Product == DispositionProduct.Oil).Select(x => $"{x.Code} {x.Name}").ShouldBe(new[]
            {
                "0 Pipeline", "1 Truck", "3 Tank cleaning", "4 Circulating", "5 Lost", "6 Sedimentation", "71 Operator change", "72 Road oil", "73 Lease use",
                "74 Lost to formation", "75 Other", "8 Skim"
            });
            codes.Where(x => x.Product == DispositionProduct.Gas).Select(x => $"{x.Code} {x.Name}").ShouldBe(new[]
            {
                "1 Lease or field fuel", "2 Transmission line", "3 Processing plant", "5 Gas lift", "6 Pressure maintenance", "7 Carbon black",
                "8 Underground storage", "10 Flared", "11 Vented"
            });
            codes.Where(x => x.TakesDirectEntry).Select(x => (x.Product, x.Name)).ShouldBe(new[] { (DispositionProduct.Oil, "Truck"), (DispositionProduct.Gas, "Processing plant") });
            codes.ShouldAllBe(x => x.IsActive && !x.InUse);
        });
    }

    [Fact]
    public async Task A_code_is_unique_for_its_product_whatever_its_case_and_the_same_number_may_be_oil_and_gas()
    {
        var tenant = await NewTenantAsync("reg-codes-unique");
        await InTenantAsync(tenant, async () =>
        {
            var made = await Codes.CreateAsync(new SaveDispositionCodeDto { Product = DispositionProduct.Oil, Code = " 9a ", Name = " Burned ", SortOrder = 500 });
            (made.Code, made.Name, made.IsActive, made.TakesDirectEntry).ShouldBe(("9a", "Burned", true, false));
            await RefusedAsync("DuplicateCode", () => Codes.CreateAsync(new SaveDispositionCodeDto { Product = DispositionProduct.Oil, Code = "9A", Name = "Again" }));
            (await Codes.CreateAsync(new SaveDispositionCodeDto { Product = DispositionProduct.Gas, Code = "9A", Name = "Gas nine" })).Code.ShouldBe("9A");
            await RefusedAsync("DuplicateCode", () => Codes.UpdateAsync(made.Id, new SaveDispositionCodeDto { Product = DispositionProduct.Oil, Code = "1", Name = "Burned" }));

            // A code keeps its product for good.
            var changed = await Codes.UpdateAsync(made.Id, new SaveDispositionCodeDto { Product = DispositionProduct.Gas, Code = "9b", Name = "Burned", IsActive = false });
            (changed.Product, changed.Code, changed.IsActive).ShouldBe((DispositionProduct.Oil, "9b", false));

            await Codes.DeleteAsync(made.Id);
            (await Codes.GetListAsync()).Items.ShouldNotContain(x => x.Id == made.Id);
        });
    }

    [Fact]
    public async Task Marking_a_code_for_direct_entry_takes_the_mark_from_the_other()
    {
        var tenant = await NewTenantAsync("reg-codes-direct");
        await InTenantAsync(tenant, async () =>
        {
            var pipeline = await CodeAsync(DispositionProduct.Oil, "0");
            await Codes.UpdateAsync(pipeline, new SaveDispositionCodeDto { Product = DispositionProduct.Oil, Code = "0", Name = "Pipeline", TakesDirectEntry = true });
        });

        await InTenantAsync(tenant, async () =>
        {
            var codes = (await Codes.GetListAsync()).Items;
            codes.Where(x => x.TakesDirectEntry).Select(x => (x.Product, x.Name)).ShouldBe(new[] { (DispositionProduct.Oil, "Pipeline"), (DispositionProduct.Gas, "Processing plant") });

            // An inactive code does not take direct entry, and the mark may be taken off altogether.
            var pipeline = codes.Single(x => x.Name == "Pipeline");
            var off = await Codes.UpdateAsync(pipeline.Id, new SaveDispositionCodeDto { Product = DispositionProduct.Oil, Code = "0", Name = "Pipeline", TakesDirectEntry = true, IsActive = false });
            off.TakesDirectEntry.ShouldBeFalse();
            (await Codes.GetListAsync()).Items.Count(x => x.Product == DispositionProduct.Oil && x.TakesDirectEntry).ShouldBe(0);
        });
    }

    [Fact]
    public async Task A_meter_type_keeps_an_oil_and_a_gas_code_and_a_ticket_disposition_an_oil_one()
    {
        var tenant = await NewTenantAsync("reg-codes-lists");
        Guid typeId = default;
        await InTenantAsync(tenant, async () =>
        {
            var pipeline = await CodeAsync(DispositionProduct.Oil, "0");
            var line = await CodeAsync(DispositionProduct.Gas, "2");
            var truck = await CodeAsync(DispositionProduct.Oil, "1");
            var type = await Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.MeterType, Name = "Sales", OilDispositionCodeId = pipeline, GasDispositionCodeId = line });
            typeId = type.Id;
            (type.OilDispositionCodeId, type.GasDispositionCodeId).ShouldBe((pipeline, line));

            var sale = (await Lists.GetItemsAsync(ListKind.RunTicketDisposition)).Items.First();
            (sale.OilDispositionCodeId, sale.GasDispositionCodeId).ShouldBe((null, null));
            (await Lists.UpdateItemAsync(sale.Id, new SaveListItemDto { Kind = sale.Kind, Name = sale.Name, SortOrder = sale.SortOrder, OilDispositionCodeId = truck }))
                .OilDispositionCodeId.ShouldBe(truck);

            // A gas code as an oil code, a code that is not there, a gas code on a ticket disposition, and a code on another list.
            await RefusedAsync("WrongProduct", () => Lists.UpdateItemAsync(type.Id, new SaveListItemDto { Kind = ListKind.MeterType, Name = "Sales", OilDispositionCodeId = line }));
            await RefusedAsync("WrongProduct", () => Lists.UpdateItemAsync(type.Id, new SaveListItemDto { Kind = ListKind.MeterType, Name = "Sales", GasDispositionCodeId = pipeline }));
            await RefusedAsync("UnknownCode", () => Lists.UpdateItemAsync(type.Id, new SaveListItemDto { Kind = ListKind.MeterType, Name = "Sales", OilDispositionCodeId = Guid.NewGuid() }));
            await RefusedAsync("CodeNotAllowedHere", () => Lists.UpdateItemAsync(sale.Id, new SaveListItemDto { Kind = sale.Kind, Name = sale.Name, GasDispositionCodeId = line }));
            await RefusedAsync("CodeNotAllowedHere", () => Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Formation, Name = "Dakota", OilDispositionCodeId = truck }));

            // In use: shown so, not deletable, but it can be made inactive and stays on the type.
            (await Codes.GetListAsync()).Items.Where(x => x.InUse).Select(x => x.Name).ShouldBe(new[] { "Pipeline", "Truck", "Transmission line" });
            await RefusedAsync("CodeInUse", () => Codes.DeleteAsync(pipeline));
            await Codes.UpdateAsync(pipeline, new SaveDispositionCodeDto { Product = DispositionProduct.Oil, Code = "0", Name = "Pipeline", IsActive = false });
        });

        await InTenantAsync(tenant, async () =>
        {
            var type = (await Lists.GetItemsAsync(ListKind.MeterType)).Items.Single(x => x.Id == typeId);
            type.OilDispositionCodeId.ShouldNotBeNull();

            // Saving the type with no codes takes them off, and the code can then go.
            var cleared = await Lists.UpdateItemAsync(typeId, new SaveListItemDto { Kind = ListKind.MeterType, Name = "Sales" });
            (cleared.OilDispositionCodeId, cleared.GasDispositionCodeId).ShouldBe((null, null));
            await Codes.DeleteAsync(await CodeAsync(DispositionProduct.Oil, "0"));
        });
    }

    [Fact]
    public async Task A_lease_keeps_its_district_and_a_battery_its_permit()
    {
        var tenant = await NewTenantAsync("reg-codes-fields");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var leases = GetRequiredService<ILeasesAppService>();
            var batteries = GetRequiredService<IBatteriesAppService>();
            var lease = await leases.GetAsync(b.LeaseId);
            var saved = await leases.UpdateAsync(lease.Id, new SaveLeaseDto { OperatorId = lease.OperatorId, Name = lease.Name, RegulatoryDistrict = " 08 " });
            saved.RegulatoryDistrict.ShouldBe("08");
            (await leases.GetListAsync()).Items.Single(x => x.Id == lease.Id).RegulatoryDistrict.ShouldBe("08");

            var battery = await batteries.GetAsync(b.BatteryId);
            var kept = await batteries.UpdateAsync(battery.Id, new SaveBatteryDto { OperatorId = battery.OperatorId, Name = battery.Name, IsActive = true, RouteId = battery.RouteId, ComminglePermit = " 00417 " });
            kept.ComminglePermit.ShouldBe("00417");
            // The battery's own page edits it too, so it carries the permit.
            (await GetRequiredService<WellheadDynamics.WellStrap.Gauging.IBatteryEquipmentAppService>().GetAsync(battery.Id)).ComminglePermit.ShouldBe("00417");
            (await batteries.UpdateAsync(battery.Id, new SaveBatteryDto { OperatorId = battery.OperatorId, Name = battery.Name, IsActive = true, RouteId = battery.RouteId, ComminglePermit = " " }))
                .ComminglePermit.ShouldBeNull();
        });
    }

    [Fact]
    public async Task Setup_is_needed_to_change_and_wells_to_read()
    {
        var tenant = await NewTenantAsync("reg-codes-perm");
        await InTenantAsync(tenant, async () =>
        {
            var first = (await Codes.GetListAsync()).Items[0];
            var save = new SaveDispositionCodeDto { Product = DispositionProduct.Oil, Code = "99", Name = "X" };
            using (Permissions.Deny(WellStrapPermissions.Setup))
            {
                (await Codes.GetListAsync()).Items.ShouldNotBeEmpty();
                await Should.ThrowAsync<AbpAuthorizationException>(() => Codes.CreateAsync(save));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Codes.UpdateAsync(first.Id, save));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Codes.DeleteAsync(first.Id));
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Codes.GetListAsync());
            }
        });
    }
}
