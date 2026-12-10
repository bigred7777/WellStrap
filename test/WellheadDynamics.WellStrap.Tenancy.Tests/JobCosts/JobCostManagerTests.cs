using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Tenancy.Wells.Events;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.JobCosts;

public class JobCostManagerTests : WellEventTestBase
{
    private JobCostManager Costs => GetRequiredService<JobCostManager>();
    private IJobCostListsAppService Lists => GetRequiredService<IJobCostListsAppService>();
    private IRepository<EventCost, Guid> CostRepository => GetRequiredService<IRepository<EventCost, Guid>>();

    private async Task RefusedAsync(string code, Func<Task> action) =>
        (await Should.ThrowAsync<BusinessException>(action)).Code.ShouldBe($"WellStrap:JobCosts:{code}");

    private async Task<Guid> ItemAsync(string name) => (await Lists.GetExpenseItemsAsync(true)).Items.Single(x => x.Name == name).Id;

    private record Job(Well Well, WellEvent Event, Guid Day1, Guid Day2, Guid Rig, Guid Pump);

    /// <summary>A pump change with two days of log on the first well.</summary>
    private async Task<Job> SeedJobAsync()
    {
        var b = await SeedBasicsAsync();
        var (well, _) = await AddWellAsync(b, "1");
        var e = await Events.CreateAsync(well, new WellEventValues(WellEventCategory.Subsurface, "Pump change", DownFrom: Ago(6, 16), BackOn: Ago(3, 9)));
        var day1 = await Events.SetDayAsync(e, null, new DateOnly(2026, 6, 2), 9.5m, "Pulled rods and pump.");
        var day2 = await Events.SetDayAsync(e, null, new DateOnly(2026, 6, 3), 3, "Hung on.");
        return new Job(well, e, day1.Id, day2.Id, await ItemAsync("Rig time"), await ItemAsync("Downhole pump"));
    }

    [Fact]
    public async Task A_cost_line_is_kept_within_its_rules()
    {
        var tenant = await NewTenantAsync("jcm-lines");
        await InTenantAsync(tenant, async () =>
        {
            var j = await SeedJobAsync();
            var company = (await Lists.CreateServiceCompanyAsync(new SaveServiceCompanyDto { Name = "Llano Well Service", IsActive = true })).Id;

            var line = await Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, 3325.00m, company, " 9.5 h at $350 "));
            (line.WellId, line.WellEventId, line.WellEventDayId, line.Amount, line.Comment).ShouldBe((j.Well.Id, j.Event.Id, j.Day1, 3325.00m, "9.5 h at $350"));
            // A credit is a negative amount.
            (await Costs.AddAsync(j.Event, j.Day2, new CostValues(j.Pump, -1200m))).Amount.ShouldBe(-1200m);
            (await Costs.AddAsync(j.Event, j.Day2, new CostValues(j.Pump, 0.01m))).Amount.ShouldBe(0.01m);
            (await Costs.AddAsync(j.Event, j.Day2, new CostValues(j.Pump, JobCostConsts.MaxAmount))).Amount.ShouldBe(9_999_999.99m);

            await RefusedAsync("AmountZero", () => Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, 0)));
            await RefusedAsync("AmountOutOfRange", () => Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, 10_000_000m)));
            await RefusedAsync("AmountOutOfRange", () => Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, -10_000_000m)));
            await RefusedAsync("AmountTooFine", () => Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, 12.345m)));
            await RefusedAsync("UnknownReference", () => Costs.AddAsync(j.Event, j.Day1, new CostValues(Guid.NewGuid(), 5)));
            await RefusedAsync("UnknownReference", () => Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, 5, Guid.NewGuid())));
            await RefusedAsync("DayNotOfEvent", () => Costs.AddAsync(j.Event, Guid.NewGuid(), new CostValues(j.Rig, 5)));

            await Costs.UpdateAsync(line, new CostValues(j.Pump, 6480m, null, " "));
            (line.ExpenseItemId, line.Amount, line.ServiceCompanyId, line.Comment).ShouldBe((j.Pump, 6480m, null, null));
            await RefusedAsync("AmountZero", () => Costs.UpdateAsync(line, new CostValues(j.Pump, 0)));
            line.Amount.ShouldBe(6480m);

            // Something switched off is not chosen for a new line, and stays on a line that has it.
            await Lists.UpdateExpenseItemAsync(j.Pump, new SaveExpenseItemDto { Name = "Downhole pump", IsActive = false });
            await RefusedAsync("InactiveReference", () => Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Pump, 5)));
            await Costs.UpdateAsync(line, new CostValues(j.Pump, 6500m));
            var other = await Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, 9));
            await RefusedAsync("InactiveReference", () => Costs.UpdateAsync(other, new CostValues(j.Pump, 9)));

            // Used on a line: neither list entry can be deleted.
            await RefusedAsync("InUse", () => Lists.DeleteExpenseItemAsync(j.Pump));
            line = await Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, 50, company));
            await RefusedAsync("InUse", () => Lists.DeleteServiceCompanyAsync(company));
            await Costs.DeleteAsync(line);
            await Lists.DeleteServiceCompanyAsync(company);
        });
    }

    [Fact]
    public async Task One_days_costs_can_be_copied_to_a_day_that_has_none()
    {
        var tenant = await NewTenantAsync("jcm-copy");
        await InTenantAsync(tenant, async () =>
        {
            var j = await SeedJobAsync();
            var first = await Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, 3325m, null, "9.5 h"));
            await Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Pump, 6480m));

            await RefusedAsync("CopySourceEmpty", () => Costs.CopyDayAsync(j.Event, j.Day2, j.Day1));
            (await Costs.CopyDayAsync(j.Event, j.Day1, j.Day2)).ShouldBe(2);
            var copied = (await Costs.OfEventAsync(j.Event.Id)).Where(x => x.WellEventDayId == j.Day2).ToList();
            copied.Select(x => (x.ExpenseItemId, x.Amount, x.Comment)).ShouldBe(new[] { (j.Rig, 3325m, (string?)"9.5 h"), (j.Pump, 6480m, null) }, ignoreOrder: true);
            copied.ShouldNotContain(x => x.Id == first.Id);
            await RefusedAsync("CopyTargetHasCosts", () => Costs.CopyDayAsync(j.Event, j.Day1, j.Day2));
            await RefusedAsync("DayNotOfEvent", () => Costs.CopyDayAsync(j.Event, Guid.NewGuid(), j.Day2));
            await RefusedAsync("DayNotOfEvent", () => Costs.CopyDayAsync(j.Event, j.Day1, Guid.NewGuid()));
            await RefusedAsync("DayNotOfEvent", () => Costs.CopyDayAsync(j.Event, j.Day1, j.Day1));

            (await Costs.CountOfDayAsync(j.Day2)).ShouldBe(2);
            (await Costs.EventsWithCostsAsync(new[] { j.Event.Id, Guid.NewGuid() })).ShouldBe(new[] { j.Event.Id });
        });
    }

    [Fact]
    public async Task An_event_carries_an_afe_and_an_expense_class()
    {
        var tenant = await NewTenantAsync("jcm-afe");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, _) = await AddWellAsync(b, "1");
            var mark = await Events.MarkDownAsync(well, Ago(2, 8), null, null);
            mark.IsFieldOnly.ShouldBeTrue();

            await Costs.SetAfeAsync(mark, " W-2611 ", 28000m);
            (mark.AfeNumber, mark.AfeAmount, mark.IsFieldOnly).ShouldBe(("W-2611", 28000m, false));
            await Costs.SetAfeAsync(mark, "W-2611", null);
            (mark.AfeNumber, mark.AfeAmount).ShouldBe(("W-2611", null));
            await RefusedAsync("AfeAmountNeedsNumber", () => Costs.SetAfeAsync(mark, " ", 5m));
            await RefusedAsync("AfeAmountNotPositive", () => Costs.SetAfeAsync(mark, "W-1", 0));
            await RefusedAsync("AfeAmountNotPositive", () => Costs.SetAfeAsync(mark, "W-1", -5));
            await RefusedAsync("AmountOutOfRange", () => Costs.SetAfeAsync(mark, "W-1", 10_000_000m));
            await RefusedAsync("AmountTooFine", () => Costs.SetAfeAsync(mark, "W-1", 1.001m));
            mark.AfeNumber.ShouldBe("W-2611");

            // Clearing the number clears the amount with it.
            await Costs.SetAfeAsync(mark, "W-2611", 100m);
            await Costs.SetAfeAsync(mark, null, null);
            (mark.AfeNumber, mark.AfeAmount, mark.IsFieldOnly).ShouldBe((null, null, true));

            // The class is part of the event, set with the rest of it; changing the rest leaves the AFE alone.
            await Costs.SetAfeAsync(mark, "C-0418", 65000m);
            await Events.UpdateAsync(mark, new WellEventValues(WellEventCategory.Subsurface, "Hole in casing", DownFrom: Ago(2, 8), ExpenseClass: ExpenseClass.Capital));
            (mark.ExpenseClass, mark.AfeNumber, mark.AfeAmount).ShouldBe((ExpenseClass.Capital, "C-0418", 65000m));
            await Costs.SetAfeAsync(mark, null, null);
            mark.IsFieldOnly.ShouldBeFalse();
            await Events.UpdateAsync(mark, new WellEventValues(WellEventCategory.Subsurface, "Hole in casing", DownFrom: Ago(2, 8)));
            mark.IsFieldOnly.ShouldBeTrue();
        });
    }

    [Fact]
    public async Task A_day_or_an_event_with_costs_goes_only_when_its_costs_may_go_too()
    {
        var tenant = await NewTenantAsync("jcm-remove");
        Guid eventId = default, day2 = default, wellId = default;
        await InTenantAsync(tenant, async () =>
        {
            var j = await SeedJobAsync();
            (eventId, day2, wellId) = (j.Event.Id, j.Day2, j.Well.Id);
            await Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, 3325m));
            await Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Pump, 6480m));
            await Costs.AddAsync(j.Event, j.Day2, new CostValues(j.Rig, 1050m));

            var refused = await Should.ThrowAsync<BusinessException>(() => Events.RemoveDayAsync(j.Event, j.Day1, mayRemoveCosts: false));
            refused.Code.ShouldBe("WellStrap:JobCosts:DayHasCosts");
            refused.Data["Count"].ShouldBe(2);
            refused = await Should.ThrowAsync<BusinessException>(() => Events.DeleteAsync(j.Event, mayRemoveCosts: false));
            refused.Code.ShouldBe("WellStrap:JobCosts:EventHasCosts");
            refused.Data["Count"].ShouldBe(3);

            await Events.RemoveDayAsync(j.Event, j.Day1, mayRemoveCosts: true);
        });

        // Read afresh, as a later request reads it.
        await InTenantAsync(tenant, async () =>
        {
            var e = await StoredEventAsync(eventId);
            e.Days.Select(x => x.Id).ShouldBe(new[] { day2 });
            (await CostRepository.GetListAsync()).Select(x => (x.WellEventDayId, x.Amount)).ShouldBe(new[] { (day2, 1050m) });

            // A day with no costs goes either way.
            var empty = await Events.SetDayAsync(e, null, new DateOnly(2026, 6, 5), 1, null);
            await Events.RemoveDayAsync(e, empty.Id, mayRemoveCosts: false);
            await Events.DeleteAsync(e, mayRemoveCosts: true);
        });

        await InTenantAsync(tenant, async () =>
        {
            (await EventRepository.GetCountAsync()).ShouldBe(0);
            (await CostRepository.GetCountAsync()).ShouldBe(0);
        });
    }

    [Fact]
    public async Task Costs_go_with_their_well()
    {
        var tenant = await NewTenantAsync("jcm-well");
        Guid wellId = default;
        await InTenantAsync(tenant, async () =>
        {
            var j = await SeedJobAsync();
            wellId = j.Well.Id;
            await Costs.AddAsync(j.Event, j.Day1, new CostValues(j.Rig, 3325m));
            await GetRequiredService<IWellsAppService>().DeleteAsync(wellId);
        });
        await InTenantAsync(tenant, async () => (await CostRepository.GetCountAsync()).ShouldBe(0));
    }
}
