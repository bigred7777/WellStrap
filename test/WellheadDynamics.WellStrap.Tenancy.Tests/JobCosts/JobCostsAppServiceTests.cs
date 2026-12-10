using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.JobCosts;

public class JobCostsAppServiceTests : JobCostTestBase
{
    [Fact]
    public async Task The_mockups_job_gives_the_mockups_figures()
    {
        var tenant = await NewTenantAsync("jcs-figures");
        var job = default(Job)!;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            job = await MockupJobAsync((await AddWellAsync(b, "5")).well.Id);
        });

        // Read afresh, as the page reads it.
        await InTenantAsync(tenant, async () =>
        {
            var costs = await Service.GetAsync(job.EventId);
            (costs.AfeNumber, costs.AfeAmount, costs.Spent, costs.Remaining, costs.PercentSpent).ShouldBe(("W-2611", 28000m, 13620m, 14380m, 48.6m));
            costs.Days.Select(x => (x.DayId, x.WorkDate, x.Hours, x.Total)).ShouldBe(new[]
            {
                (job.Day1, new DateOnly(2026, 6, 2), (decimal?)9.5m, 12395m), (job.Day2, new DateOnly(2026, 6, 3), (decimal?)3m, 1225m)
            });
            // In the order they were entered.
            costs.Days[0].Lines.Select(x => (x.ExpenseItemName, x.ExpenseItemCode, x.Amount)).ShouldBe(new[]
            {
                ("Rig time", "8310", 3325m), ("Downhole pump", "8320", 6480m), ("Rods", "8322", 1140m), ("Trucking", "8350", 650m), ("Supervision", "8390", 800m)
            });
            costs.Days[1].Lines.Last().Amount.ShouldBe(-1200m);
            costs.ByExpenseItem.Select(x => (x.Name, x.Amount)).ShouldBe(new[]
            {
                ("Downhole pump", 5280m), ("Rig time", 4375m), ("Supervision", 1200m), ("Rods", 1140m), ("Chemicals", 975m), ("Trucking", 650m)
            });
            costs.SharedAfe.ShouldBeNull();

            // Every total is the sum of the lines beside it.
            foreach (var day in costs.Days)
            {
                day.Total.ShouldBe(day.Lines.Sum(x => x.Amount));
            }

            costs.Spent.ShouldBe(costs.Days.Sum(x => x.Total));
            costs.ByExpenseItem.Sum(x => x.Amount).ShouldBe(costs.Spent);
        });
    }

    [Fact]
    public async Task Lines_are_changed_removed_and_copied_and_the_totals_follow()
    {
        var tenant = await NewTenantAsync("jcs-lines");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var wellId = (await AddWellAsync(b, "1")).well.Id;
            var job = await JobAsync(wellId);
            var company = (await Lists.CreateServiceCompanyAsync(new SaveServiceCompanyDto { Name = "Llano Well Service", ShortName = "Llano" })).Id;

            var costs = await Service.AddCostAsync(job.EventId, job.Day1, await CostAsync("Rig time", 3325.5m, company, " 9.5 h "));
            var line = costs.Days[0].Lines.Single();
            (line.ServiceCompanyId, line.ServiceCompanyName, line.Comment, line.Amount).ShouldBe((company, "Llano Well Service", "9.5 h", 3325.5m));
            (costs.Spent, costs.Remaining, costs.PercentSpent, costs.AfeNumber).ShouldBe((3325.5m, null, null, null));
            costs.Days[1].Lines.ShouldBeEmpty();

            costs = await Service.UpdateCostAsync(job.EventId, line.Id, await CostAsync("Rods", 0.01m));
            (costs.Spent, costs.Days[0].Lines.Single().ExpenseItemName, costs.Days[0].Lines.Single().ServiceCompanyName).ShouldBe((0.01m, "Rods", null));

            costs = await Service.CopyDayAsync(job.EventId, job.Day2, job.Day1);
            (costs.Days[1].Total, costs.Spent).ShouldBe((0.01m, 0.02m));
            (await Should.ThrowAsync<BusinessException>(() => Service.CopyDayAsync(job.EventId, job.Day2, job.Day1))).Code.ShouldBe("WellStrap:JobCosts:CopyTargetHasCosts");

            costs = await Service.DeleteCostAsync(job.EventId, line.Id);
            (costs.Days[0].Lines.Count, costs.Spent).ShouldBe((0, 0.01m));

            // A line is reached only through its own event.
            var other = await JobAsync(wellId, "Tubing leak");
            var theirs = costs.Days[1].Lines.Single().Id;
            (await Should.ThrowAsync<EntityNotFoundException>(() => Service.UpdateCostAsync(other.EventId, theirs, new SaveCostDto { ExpenseItemId = line.ExpenseItemId, Amount = 5 }))).Id.ShouldBe(theirs);
            (await Should.ThrowAsync<EntityNotFoundException>(() => Service.DeleteCostAsync(other.EventId, theirs))).Id.ShouldBe(theirs);
            (await Should.ThrowAsync<BusinessException>(() => Service.AddCostAsync(other.EventId, job.Day1, new SaveCostDto { ExpenseItemId = line.ExpenseItemId, Amount = 5 }))).Code.ShouldBe("WellStrap:JobCosts:DayNotOfEvent");
            (await Should.ThrowAsync<BusinessException>(() => Service.CopyDayAsync(other.EventId, other.Day1, job.Day2))).Code.ShouldBe("WellStrap:JobCosts:DayNotOfEvent");
            (await Should.ThrowAsync<BusinessException>(() => Service.AddCostAsync(job.EventId, job.Day1, new SaveCostDto { ExpenseItemId = line.ExpenseItemId, Amount = 1.005m }))).Code.ShouldBe("WellStrap:JobCosts:AmountTooFine");
            // Beyond the largest amount is stopped at the door, before the rules are asked.
            await Should.ThrowAsync<Volo.Abp.Validation.AbpValidationException>(() => Service.AddCostAsync(job.EventId, job.Day1, new SaveCostDto { ExpenseItemId = line.ExpenseItemId, Amount = 10_000_000m }));
            (await Service.AddCostAsync(job.EventId, job.Day1, new SaveCostDto { ExpenseItemId = line.ExpenseItemId, Amount = -9_999_999.99m })).Spent.ShouldBe(-9_999_999.98m);
        });
    }

    [Fact]
    public async Task An_afe_shared_by_several_events_is_one_budget()
    {
        var tenant = await NewTenantAsync("jcs-shared");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var one = (await AddWellAsync(b, "1")).well.Id;
            var two = (await AddWellAsync(b, "2")).well.Id;
            var first = await MockupJobAsync(one);
            var second = await JobAsync(two, "Tubing leak", " w-2611", 20000m);
            await Service.AddCostAsync(second.EventId, second.Day1, await CostAsync("Tubing", 8320m));
            var third = await JobAsync(two, "Hot oil", "W-2611 ");
            var apart = await JobAsync(two, "Rod part", "W-2612", 99000m);
            await Service.AddCostAsync(apart.EventId, apart.Day1, await CostAsync("Rods", 700m));

            var costs = await Service.GetAsync(first.EventId);
            (costs.SharedAfe!.EventCount, costs.SharedAfe.Spent, costs.SharedAfe.Budget, costs.SharedAfe.OfVisibleOnly).ShouldBe((3, 21940m, 28000m, false));
            // The event's own figures stay its own.
            (costs.Spent, costs.Remaining).ShouldBe((13620m, 14380m));

            costs = await Service.GetAsync(third.EventId);
            (costs.AfeNumber, costs.AfeAmount, costs.Remaining, costs.SharedAfe!.Budget, costs.SharedAfe.Spent).ShouldBe(("W-2611", null, null, 28000m, 21940m));
            (await Service.GetAsync(apart.EventId)).SharedAfe.ShouldBeNull();

            // Taking the number away takes the amount with it, and the event out of the AFE.
            costs = await Service.SetAfeAsync(second.EventId, new SetAfeDto { AfeNumber = " " });
            (costs.AfeNumber, costs.AfeAmount, costs.SharedAfe).ShouldBe((null, null, null));
            (await Service.GetAsync(first.EventId)).SharedAfe!.EventCount.ShouldBe(2);
            (await Should.ThrowAsync<BusinessException>(() => Service.SetAfeAsync(second.EventId, new SetAfeDto { AfeAmount = 5 }))).Code.ShouldBe("WellStrap:JobCosts:AfeAmountNeedsNumber");

            var totals = (await Service.GetForWellAsync(two)).Items;
            totals.Select(x => (x.EventId, x.Total, x.LineCount)).ShouldBe(new[] { (second.EventId, 8320m, 1), (apart.EventId, 700m, 1) }, ignoreOrder: true);
        });
    }

    [Fact]
    public async Task An_event_with_a_cost_or_an_afe_is_more_than_a_mark()
    {
        var tenant = await NewTenantAsync("jcs-mark");
        Guid marked = default, withAfe = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var one = (await AddWellAsync(b, "1")).well.Id;
            var two = (await AddWellAsync(b, "2")).well.Id;
            marked = (await EventService.MarkDownAsync(one, new MarkDownDto { DownFrom = Ago(2, 8) })).Id;
            withAfe = (await EventService.MarkDownAsync(two, new MarkDownDto { DownFrom = Ago(2, 8) })).Id;
            (await EventService.GetAsync(withAfe)).IsFieldOnly.ShouldBeTrue();
            await Service.SetAfeAsync(withAfe, new SetAfeDto { AfeNumber = "W-1" });
            var e = await EventService.UpdateAsync(marked, new SaveWellEventDto { Category = WellEventCategory.Subsurface, Summary = "Rod part", DownFrom = Ago(2, 8), ExpenseClass = ExpenseClass.Workover });
            (e.ExpenseClass, e.IsFieldOnly).ShouldBe((ExpenseClass.Workover, false));
        });
        await InTenantAsync(tenant, async () =>
        {
            var e = await EventService.GetAsync(withAfe);
            (e.AfeNumber, e.IsFieldOnly).ShouldBe(("W-1", false));
            (await EventService.GetListAsync(new WellEventListInput())).Items.ShouldAllBe(x => !x.IsFieldOnly);
        });
    }
}
