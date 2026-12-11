using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Regulatory;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Regulatory;

public class RegulatoryMonthTests : RegulatoryTestBase
{
    [Fact]
    public async Task One_id_for_both_wells_is_one_line_that_balances_and_matches_the_battery()
    {
        var tenant = await NewTenantAsync("reg-one");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedRegAsync();
            var month = await MonthAsync();

            var line = month.Lines.ShouldHaveSingleItem();
            (line.Kind, line.District, line.RegulatoryId, line.Label, line.ClassName, line.BatteryName, line.ComminglePermit)
                .ShouldBe((LineKind.Id, "08", "L-100", "Arroyo State", "Oil", "Arroyo Central", null));
            Figures(line).ShouldBe((200, 250, 170, 0, 280, 520, 520, 0));
            (line.OilOpening + line.OilProduction - line.OilDispositions - line.OilNoCode).ShouldBe(line.OilClosing);

            // What the battery itself has for the month.
            var days = await StoredAsync<BatteryDailyProduction>(x => x.BatteryId == s.B.BatteryId && x.Date >= D(1) && x.Date <= D(5));
            (days.Sum(x => x.Oil), days.Sum(x => x.Gas), days.Single(x => x.Date == D(5)).OilStock).ShouldBe((250, 520, 280));

            // By code and by what it was entered as.
            var pipeline = (await CodeAsync(DispositionProduct.Oil, "Pipeline")).Id;
            var truck = (await CodeAsync(DispositionProduct.Oil, "Truck")).Id;
            var transmission = (await CodeAsync(DispositionProduct.Gas, "Transmission line")).Id;
            var plant = (await CodeAsync(DispositionProduct.Gas, "Processing plant")).Id;
            line.Dispositions.Select(x => (x.Product, x.CodeId, x.Meters, x.Tickets, x.Direct, x.Total)).ShouldBe(new (DispositionProduct, Guid?, decimal, decimal, decimal, decimal)[]
            {
                (DispositionProduct.Oil, pipeline, 50, 0, 0, 50), (DispositionProduct.Oil, truck, 0, 120, 0, 120),
                (DispositionProduct.Gas, transmission, 500, 0, 0, 500), (DispositionProduct.Gas, plant, 0, 0, 20, 20)
            }, ignoreOrder: true);

            (month.Year, month.Month, month.IsPartial).ShouldBe((D(1).Year, D(1).Month, false));
            (month.Totals.OilOpening, month.Totals.OilProduction, month.Totals.OilDispositions, month.Totals.OilClosing, month.Totals.GasProduction).ShouldBe((200, 250, 170, 280, 520));
            month.Codes.Count(x => x.Product == DispositionProduct.Oil).ShouldBe(12);
            month.Checks.NoCode.ShouldBeEmpty();
            month.Checks.NoId.ShouldBeEmpty();
            month.Checks.DaysNotAllocated.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Each_well_its_own_id_gives_two_lines_that_add_to_the_battery_and_are_rounded_at_the_end()
    {
        var tenant = await NewTenantAsync("reg-two");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedRegAsync();
            await OwnIdsAsync(s);
            var month = await MonthAsync();

            month.Lines.Select(x => (x.RegulatoryId, x.Label)).ShouldBe(new[] { ("C-2", "Arroyo State # 2"), ("W-1", "Arroyo State # 1") });
            // Three quarters and one quarter of 250 made and 170 gone, each rounded for itself.
            Figures(month.Lines[1]).ShouldBe((150, 188, 128, 0, 210, 390, 390, 0));
            Figures(month.Lines[0]).ShouldBe((50, 63, 43, 0, 70, 130, 130, 0));
            // A total is the rounding of the sum, not the sum of the rounded lines.
            (month.Totals.OilOpening, month.Totals.OilProduction, month.Totals.OilDispositions, month.Totals.OilClosing).ShouldBe((200, 250, 170, 280));
        });
    }

    [Fact]
    public async Task The_id_falls_back_from_completion_to_well_to_lease_and_none_is_listed()
    {
        var tenant = await NewTenantAsync("reg-fallback");
        Reg s = null!;
        await InTenantAsync(tenant, async () =>
        {
            s = await SeedRegAsync();
            s.One.RegulatoryId = " W-1 ";
            await GetRequiredService<IRepository<Well, Guid>>().UpdateAsync(s.One, autoSave: true);
            s.C1.RegulatoryId = "C-1";
            await GetRequiredService<IRepository<Completion, Guid>>().UpdateAsync(s.C1, autoSave: true);
            (await MonthAsync()).Lines.Select(x => (x.RegulatoryId, x.Label)).ShouldBe(new[] { ("C-1", "Arroyo State # 1"), ("L-100", "Arroyo State") });

            s.C1.RegulatoryId = null;
            await GetRequiredService<IRepository<Completion, Guid>>().UpdateAsync(s.C1, autoSave: true);
            (await MonthAsync()).Lines.Select(x => x.RegulatoryId).ShouldBe(new[] { "L-100", "W-1" });

            await GetRequiredService<ILeasesAppService>().UpdateAsync(s.B.LeaseId, new SaveLeaseDto { OperatorId = s.B.OperatorId, Name = "Arroyo State", RegulatoryDistrict = "08" });
        });

        await InTenantAsync(tenant, async () =>
        {
            var month = await MonthAsync();
            month.Lines.Select(x => (x.Kind, x.RegulatoryId, x.Label)).ShouldBe(new[] { (LineKind.Id, "W-1", "Arroyo State # 1"), (LineKind.NoId, null, "Arroyo State # 2") });
            Figures(month.Lines[1]).ShouldBe((50, 63, 43, 0, 70, 130, 130, 0));
            month.Checks.NoId.Select(x => (x.WellId, x.WellName)).ShouldBe(new[] { (s.Two.Id, "Arroyo State # 2") });
        });
    }

    [Fact]
    public async Task Production_equals_what_the_wells_were_allocated_in_the_month()
    {
        var tenant = await NewTenantAsync("reg-agrees");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedRegAsync();
            await OwnIdsAsync(s);
            var month = await MonthAsync();

            var report = await RunAsync("well-allocations-monthly", x => { x.From = D(1); x.To = D(5); });
            var oil = Column(report, "oil").Sum(x => (decimal)x!);
            var gas = Column(report, "gas").Sum(x => (decimal)x!);
            (month.Totals.OilProduction, month.Totals.GasProduction).ShouldBe((Math.Round(oil), Math.Round(gas)));
            (oil, gas).ShouldBe((250, 520));
        });
    }

    [Fact]
    public async Task A_ticket_with_no_disposition_a_type_with_no_code_and_a_meter_with_no_type_are_no_code_and_are_listed()
    {
        var tenant = await NewTenantAsync("reg-nocode");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SetUpAsync();
            var loose = await MeterAsync(s.B.BatteryId, "Test meter", MeterProduct.Oil, MeterCounts.Counted, null);
            var skim = await MeterAsync(s.B.BatteryId, "Load oil", MeterProduct.Oil, MeterCounts.Deducted, s.SalesType);
            await EnterAsync(s);
            await ReadOnAsync(loose, D(1), 0);
            await ReadOnAsync(loose, D(2), 5);
            await ReadOnAsync(skim, D(1), 0);
            await ReadOnAsync(skim, D(2), 4);
            await TicketOnAsync(s.Tank, D(4), new TicketValues("T-2", Barrels: 30));
            await Lists.UpdateItemAsync(s.SalesType, new SaveListItemDto
            {
                Kind = ListKind.MeterType, Name = "Sales", OilDispositionCodeId = (await CodeAsync(DispositionProduct.Oil, "Pipeline")).Id
            });

            var month = await MonthAsync();
            var line = month.Lines.ShouldHaveSingleItem();
            // Made: 250, the loose meter's 5, the ticket's 30, less the 4 deducted. Gone under a code: 170 less the 4.
            Figures(line).ShouldBe((200, 281, 166, 35, 280, 520, 20, 500));
            line.Dispositions.Single(x => x.CodeId == (Guid?)null && x.Product == DispositionProduct.Oil).ShouldSatisfyAllConditions(
                x => x.Meters.ShouldBe(5), x => x.Tickets.ShouldBe(30));

            month.Checks.NoCode.Select(x => (x.Product, x.Source, x.Reason, x.Label, x.Volume, x.BatteryName)).ShouldBe(new[]
            {
                (DispositionProduct.Oil, DispositionSource.Meter, NoCodeReason.MeterHasNoType, "Test meter", 5m, "Arroyo Central"),
                (DispositionProduct.Oil, DispositionSource.Ticket, NoCodeReason.TicketHasNoDisposition, "Run tickets with no disposition", 30m, "Arroyo Central"),
                (DispositionProduct.Gas, DispositionSource.Meter, NoCodeReason.TypeHasNoCode, "Sales", 500m, "Arroyo Central")
            });
        });
    }

    [Fact]
    public async Task An_inactive_code_still_reports()
    {
        var tenant = await NewTenantAsync("reg-inactive");
        await InTenantAsync(tenant, async () =>
        {
            await SeedRegAsync();
            var pipeline = await CodeAsync(DispositionProduct.Oil, "Pipeline");
            await Codes.UpdateAsync(pipeline.Id, new SaveDispositionCodeDto { Product = DispositionProduct.Oil, Code = "0", Name = "Pipeline", IsActive = false });
            var other = await CodeAsync(DispositionProduct.Oil, "Other");
            await Codes.UpdateAsync(other.Id, new SaveDispositionCodeDto { Product = DispositionProduct.Oil, Code = "75", Name = "Other", IsActive = false });

            var month = await MonthAsync();
            Figures(month.Lines.Single()).ShouldBe((200, 250, 170, 0, 280, 520, 520, 0));
            // The codes are the active ones and any other the month used.
            month.Codes.ShouldContain(x => x.Id == pipeline.Id && !x.IsActive);
            month.Codes.ShouldNotContain(x => x.Id == other.Id);
        });
    }

    [Fact]
    public async Task Direct_entry_goes_to_the_code_that_takes_it_or_to_no_code()
    {
        var tenant = await NewTenantAsync("reg-direct");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedRegAsync();
            await DirectOnAsync(s.B.BatteryId, D(2), 6, 0, 0);
            var truck = await CodeAsync(DispositionProduct.Oil, "Truck");
            var plant = await CodeAsync(DispositionProduct.Gas, "Processing plant");

            var line = (await MonthAsync()).Lines.Single();
            Figures(line).ShouldBe((200, 256, 176, 0, 280, 520, 520, 0));
            line.Dispositions.Single(x => x.CodeId == truck.Id).Direct.ShouldBe(6);
            line.Dispositions.Single(x => x.CodeId == plant.Id).Direct.ShouldBe(20);

            await Codes.UpdateAsync(plant.Id, new SaveDispositionCodeDto { Product = DispositionProduct.Gas, Code = "3", Name = "Processing plant", TakesDirectEntry = false });
            var month = await MonthAsync();
            Figures(month.Lines.Single()).ShouldBe((200, 256, 176, 0, 280, 520, 500, 20));
            month.Checks.NoCode.Select(x => (x.Product, x.Source, x.Reason, x.Label, x.Volume)).ShouldBe(new[]
            {
                (DispositionProduct.Gas, DispositionSource.DirectEntry, NoCodeReason.NoCodeTakesDirectEntry, "Direct entry", 20m)
            });
        });
    }

    [Fact]
    public async Task A_completion_that_moved_battery_mid_month_is_on_both_batteries()
    {
        var tenant = await NewTenantAsync("reg-moved");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SetUpAsync();
            await ChangeOnAsync(s.C2, D(4), s.B.ActiveValues with { BatteryId = s.B.Battery2Id });
            await EnterAsync(s);
            await DirectOnAsync(s.B.Battery2Id, D(4), 8, 0, 0);
            await DirectOnAsync(s.B.Battery2Id, D(5), 8, 0, 0);
            var battery = await BatteryAsync(s.B.Battery2Id);
            await GetRequiredService<IBatteriesAppService>().UpdateAsync(battery.Id, new SaveBatteryDto { OperatorId = battery.OperatorId, Name = battery.Name, ComminglePermit = "P-7" });

            var month = await MonthAsync();
            month.Lines.Select(x => (x.RegulatoryId, x.BatteryName, x.ComminglePermit)).ShouldBe(new[] { ("L-100", "Arroyo Central", null), ("L-100", "Bluff North", "P-7") });
            Figures(month.Lines[0]).ShouldBe((200, 250, 170, 0, 280, 520, 520, 0));
            Figures(month.Lines[1]).ShouldBe((0, 16, 16, 0, 0, 0, 0, 0));
            (month.Totals.OilProduction, month.Totals.OilDispositions).ShouldBe((266, 186));
        });
    }

    [Fact]
    public async Task Days_not_closed_and_days_not_allocated_are_counted_and_an_unallocated_day_is_its_own_line()
    {
        var tenant = await NewTenantAsync("reg-days");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedRegAsync();
            await CloseAsync(s.B.BatteryId, Ago(D(3)));
            // Nothing flows to the second battery, so what is typed in there is nobody's.
            await DirectOnAsync(s.B.Battery2Id, D(2), 9, 0, 4);

            var month = await MonthAsync();
            var daysInMonth = DateTime.DaysInMonth(D(1).Year, D(1).Month);
            month.Checks.DaysNotClosed.Select(x => (x.BatteryName, x.Dates.First(), x.Dates.Count)).ShouldBe(new[]
            {
                ("Arroyo Central", D(4), daysInMonth - 3), ("Bluff North", D(1), daysInMonth)
            });
            month.Checks.DaysNotAllocated.Select(x => (x.BatteryName, string.Join(",", x.Dates))).ShouldBe(new[] { ("Bluff North", D(2).ToString()) });

            month.Lines.Select(x => (x.Kind, x.RegulatoryId, x.Label, x.BatteryName)).ShouldBe(new[]
            {
                (LineKind.Id, "L-100", "Arroyo State", "Arroyo Central"), (LineKind.NotAllocated, null, "Not allocated", "Bluff North")
            });
            Figures(month.Lines[1]).ShouldBe((0, 9, 9, 0, 0, 4, 4, 0));
        });
    }

    [Fact]
    public async Task A_limited_user_gets_only_their_lines_a_partial_note_and_no_not_allocated_line()
    {
        var tenant = await NewTenantAsync("reg-limited");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedRegAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, s.B.RouteId));

            // While both wells share the lease's ID, the user's line under that ID is their well's part only.
            var shared = await AsUserAsync(user, () => MonthAsync());
            shared.IsPartial.ShouldBeTrue();
            Figures(shared.Lines.ShouldHaveSingleItem()).ShouldBe((150, 188, 128, 0, 210, 390, 390, 0));
            (shared.Lines[0].RegulatoryId, shared.Lines[0].Label).ShouldBe(("L-100", "Arroyo State"));

            await OwnIdsAsync(s);
            // A day nobody is allocated on the first battery, the day after both wells went down: its own line
            // for those who see everything.
            await ChangeOnAsync(s.C1, D(6), s.B.ActiveValues with { StatusId = s.B.ShutIn });
            await ChangeOnAsync(s.C2, D(6), s.B.ActiveValues with { StatusId = s.B.ShutIn, RouteId = s.B.Route2Id, ForemanId = s.B.Foreman2Id });
            await DirectOnAsync(s.B.BatteryId, D(7), 0, 0, 7);
            (await MonthAsync()).Lines.Select(x => x.Kind).ShouldBe(new[] { LineKind.Id, LineKind.Id, LineKind.NotAllocated });

            var month = await AsUserAsync(user, () => MonthAsync());
            month.IsPartial.ShouldBeTrue();
            var line = month.Lines.ShouldHaveSingleItem();
            (line.RegulatoryId, line.Label).ShouldBe(("W-1", "Arroyo State # 1"));
            // Their share is still of the whole battery.
            Figures(line).ShouldBe((150, 188, 128, 0, 210, 390, 390, 0));
            (month.Totals.OilProduction, month.Totals.GasProduction).ShouldBe((188, 390));
            month.Checks.NoId.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task An_operator_filter_keeps_only_that_operators_batteries()
    {
        var tenant = await NewTenantAsync("reg-operator");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedRegAsync();
            var other = await GetRequiredService<IOperatorsAppService>().CreateAsync(new SaveOperatorDto { Name = "Mesa Rim Petroleum" });
            var battery = await GetRequiredService<IBatteriesAppService>().CreateAsync(new SaveBatteryDto { OperatorId = other.Id, Name = "Mesa Rim 1" });
            await DirectOnAsync(battery.Id, D(2), 7, 0, 0);

            (await MonthAsync()).Lines.Select(x => x.BatteryName).ShouldBe(new[] { "Arroyo Central", "Mesa Rim 1" });
            (await MonthAsync(s.B.OperatorId)).Lines.Select(x => x.BatteryName).ShouldBe(new[] { "Arroyo Central" });
            var theirs = await MonthAsync(other.Id);
            theirs.Lines.Select(x => x.BatteryName).ShouldBe(new[] { "Mesa Rim 1" });
            theirs.Checks.DaysNotClosed.Select(x => x.BatteryName).ShouldBe(new[] { "Mesa Rim 1" });
        });
    }

    [Fact]
    public async Task Reports_and_production_are_both_needed()
    {
        var tenant = await NewTenantAsync("reg-perm");
        await InTenantAsync(tenant, async () =>
        {
            foreach (var permission in new[] { WellStrapPermissions.Reports, WellStrapPermissions.Production.Default })
            {
                using (Permissions.Deny(permission))
                {
                    await Should.ThrowAsync<AbpAuthorizationException>(() => MonthAsync());
                    await Should.ThrowAsync<AbpAuthorizationException>(() => Regulatory.GetFileAsync(Ask()));
                }
            }

            (await MonthAsync()).Lines.ShouldBeEmpty();
        });
    }
}
