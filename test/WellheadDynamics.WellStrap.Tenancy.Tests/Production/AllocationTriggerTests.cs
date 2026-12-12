using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Production;

/// <summary>Every save that changes what an allocation rests on leaves the stored allocations right.</summary>
public class AllocationTriggerTests : ProductionTestBase
{
    private IWellsAppService Wells => GetRequiredService<IWellsAppService>();

    /// <summary>
    /// Three producers on the first battery, tested sixty days ago at 4.20, 3.10 and 18.40, and five
    /// days (6 to 2 days ago) on which both batteries made something.
    /// </summary>
    private record Site(Basics B, Completion One, Completion Two, Completion Three);

    private async Task<Site> SeedSiteAsync()
    {
        var b = await SeedBasicsAsync();
        var one = (await AddWellAsync(b, "1")).completion;
        var two = (await AddWellAsync(b, "2")).completion;
        var three = (await AddWellAsync(b, "3")).completion;
        await TestsApp.SaveAsync(one.Id, new SaveWellTestDto { Date = Day(60), Oil = 4.20m });
        await TestsApp.SaveAsync(two.Id, new SaveWellTestDto { Date = Day(60), Oil = 3.10m });
        await TestsApp.SaveAsync(three.Id, new SaveWellTestDto { Date = Day(60), Oil = 18.40m });
        foreach (var day in new[] { 6, 5, 4, 3, 2 })
        {
            await DirectAsync(b.BatteryId, day, 25.70m, 0, 0);
            await DirectAsync(b.Battery2Id, day, 10, 0, 0);
        }

        return new Site(b, one, two, three);
    }

    private static SaveAssignmentDto Assign(Site s, int daysAgo, Guid? statusId = null, Guid? batteryId = null) => new()
    {
        EffectiveDate = Day(daysAgo), StatusId = statusId ?? s.B.Active, ClassId = s.B.Oil, LiftTypeId = s.B.Rod,
        BatteryId = batteryId ?? s.B.BatteryId
    };

    private async Task EverythingMatchesAsync(Site s)
    {
        (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
        (await Allocations.MatchesRebuildAsync(s.B.Battery2Id)).ShouldBeTrue();
        await AllocatedDaysThatAddUpAsync(s.B.BatteryId);
        await AllocatedDaysThatAddUpAsync(s.B.Battery2Id);
    }

    [Fact]
    public async Task Saving_a_gauge_allocates_the_day_and_deleting_it_takes_the_allocation_away()
    {
        var tenant = await NewTenantAsync("trig-gauge");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            // Entered through the manager and the gauging calculator, as the seed did.
            (await OilAsync(3, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 4.20m, 3.10m, 18.40m });

            // And through the sheet, as a pumper does.
            await SaveAsync(s.B.BatteryId, 1, x => x.Direct = new SaveDirectDto { Oil = 51.40m });
            (await OilAsync(1, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 8.40m, 6.20m, 36.80m });
            await SaveAsync(s.B.BatteryId, 1, x => x.Direct = new SaveDirectDto { Oil = 25.70m });
            (await OilAsync(1, s.One))[0].ShouldBe(4.20m);

            await SaveAsync(s.B.BatteryId, 1, x => x.Direct = new SaveDirectDto { Remove = true });
            (await WellDayAsync(s.One, 1)).ShouldBeNull();
            (await BatteryDayAsync(s.B.BatteryId, 1)).ShouldBeNull();
            await EverythingMatchesAsync(s);
        });
    }

    [Fact]
    public async Task A_new_test_changes_shares_from_its_date_up_to_the_next_test()
    {
        var tenant = await NewTenantAsync("trig-test");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(3), Oil = 4.20m });

            // A test five days ago moves days 5 and 4; from day 3 the later test still rules.
            await TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(5), Oil = 8.50m });

            (await OilAsync(6, s.One))[0].ShouldBe(4.20m);
            (await OilAsync(5, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 7.28m, 2.66m, 15.76m });
            (await OilAsync(4, s.One))[0].ShouldBe(7.28m);
            (await OilAsync(3, s.One))[0].ShouldBe(4.20m);
            (await WellDayAsync(s.One, 2))!.TestDate.ShouldBe(Day(3));
            await EverythingMatchesAsync(s);

            // Changing it, and entering one through the sheet, do the same.
            await TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(5), Oil = 4.20m });
            (await OilAsync(5, s.One))[0].ShouldBe(4.20m);
            var sheet = await TestsApp.GetSheetAsync(s.B.BatteryId, new GetSheetInput { Date = Day(4) });
            await TestsApp.SaveSheetAsync(s.B.BatteryId, new SaveTestSheetDto
            {
                Date = Day(4), Version = sheet.Version, Rows = { new SaveTestRowDto { CompletionId = s.Two.Id, Oil = 6.20m } }
            });
            (await OilAsync(5, s.Two))[0].ShouldBe(3.10m);
            (await OilAsync(4, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 3.75m, 5.53m, 16.42m });
            (await OilAsync(2, s.Two))[0].ShouldBe(5.53m);
            await EverythingMatchesAsync(s);
        });
    }

    [Fact]
    public async Task Removing_a_test_or_unmarking_it_falls_back_to_the_one_before()
    {
        var tenant = await NewTenantAsync("trig-untest");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(5), Oil = 8.50m });
            (await OilAsync(4, s.One))[0].ShouldBe(7.28m);

            await TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(5), Oil = 8.50m, UseForAllocation = false });
            (await OilAsync(4, s.One))[0].ShouldBe(4.20m);
            (await WellDayAsync(s.One, 4))!.TestDate.ShouldBe(Day(60));
            await EverythingMatchesAsync(s);

            await TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(5), Oil = 8.50m });
            (await OilAsync(4, s.One))[0].ShouldBe(7.28m);
            await TestsApp.DeleteAsync(s.One.Id, new DeleteEntryInput { Date = Day(5) });
            (await OilAsync(4, s.One))[0].ShouldBe(4.20m);
            await EverythingMatchesAsync(s);

            // Taking away a well's only test leaves its battery's days without one.
            await TestsApp.DeleteAsync(s.Two.Id, new DeleteEntryInput { Date = Day(60) });
            (await BatteryDayAsync(s.B.BatteryId, 4))!.OilStatus.ShouldBe(AllocationStatus.NoTest);
            (await OilAsync(4, s.One))[0].ShouldBeNull();
            await EverythingMatchesAsync(s);
        });
    }

    [Fact]
    public async Task Moving_a_well_recalculates_both_batteries_from_that_date()
    {
        var tenant = await NewTenantAsync("trig-move");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            (await BatteryDayAsync(s.B.Battery2Id, 4))!.OilStatus.ShouldBe(AllocationStatus.NoProducingWell);

            await Wells.RecordChangeAsync(s.Three.WellId, s.Three.Id, Assign(s, 4, batteryId: s.B.Battery2Id));

            (await OilAsync(5, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 4.20m, 3.10m, 18.40m });
            (await OilAsync(4, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 14.79m, 10.91m, 10m });
            (await WellDayAsync(s.Three, 2))!.BatteryId.ShouldBe(s.B.Battery2Id);
            (await BatteryDayAsync(s.B.Battery2Id, 5))!.OilStatus.ShouldBe(AllocationStatus.NoProducingWell);
            await EverythingMatchesAsync(s);
        });
    }

    [Fact]
    public async Task Correcting_and_deleting_a_history_row_recalculate()
    {
        var tenant = await NewTenantAsync("trig-correct");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await Wells.RecordChangeAsync(s.Three.WellId, s.Three.Id, Assign(s, 4, batteryId: s.B.Battery2Id));
            var moved = (await CompletionAsync(s.Three.Id)).Assignments.Single(x => x.EffectiveDate == Day(4));

            // It was really three days ago, not four: day 4 goes back to the first battery.
            await Wells.CorrectAssignmentAsync(s.Three.WellId, s.Three.Id, moved.Id, Assign(s, 3, batteryId: s.B.Battery2Id));
            (await OilAsync(4, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 4.20m, 3.10m, 18.40m });
            (await OilAsync(3, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 14.79m, 10.91m, 10m });
            (await BatteryDayAsync(s.B.Battery2Id, 4))!.OilStatus.ShouldBe(AllocationStatus.NoProducingWell);
            await EverythingMatchesAsync(s);

            // It never moved at all.
            await Wells.DeleteAssignmentAsync(s.Three.WellId, s.Three.Id, moved.Id);
            (await OilAsync(3, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 4.20m, 3.10m, 18.40m });
            (await WellDayAsync(s.Three, 2))!.BatteryId.ShouldBe(s.B.BatteryId);
            (await BatteryDayAsync(s.B.Battery2Id, 2))!.Participants.ShouldBe(0);
            await EverythingMatchesAsync(s);
        });
    }

    [Fact]
    public async Task Shutting_a_well_in_and_adding_a_well_recalculate()
    {
        var tenant = await NewTenantAsync("trig-status");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            await Wells.RecordChangeAsync(s.One.WellId, s.One.Id, Assign(s, 4, statusId: s.B.ShutIn));
            (await OilAsync(5, s.One))[0].ShouldBe(4.20m);
            (await OilAsync(4, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 0m, 3.71m, 21.99m });
            await EverythingMatchesAsync(s);

            // A new completion on the battery, effective three days ago and not yet tested, stops those days.
            var well = await GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<Well, Guid>>().GetAsync(s.Two.WellId);
            await Wells.AddCompletionAsync(s.Two.WellId, well.Wellbores.Single().Id, new SaveCompletionDto
            {
                Name = "Upper zone", FirstAssignment = Assign(s, 3)
            });
            (await BatteryDayAsync(s.B.BatteryId, 4))!.OilStatus.ShouldBe(AllocationStatus.Allocated);
            var day = (await BatteryDayAsync(s.B.BatteryId, 3))!;
            (day.OilStatus, day.LackingTest, day.Participants).ShouldBe((AllocationStatus.NoTest, 1, 4));
            await EverythingMatchesAsync(s);

            // Deleting it again puts them back.
            var added = (await GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<Completion, Guid>>()
                .GetAsync(x => x.WellId == s.Two.WellId && x.Name == "Upper zone")).Id;
            await Wells.DeleteCompletionAsync(s.Two.WellId, added);
            (await BatteryDayAsync(s.B.BatteryId, 3))!.OilStatus.ShouldBe(AllocationStatus.Allocated);
            (await OilAsync(3, s.Two))[0].ShouldBe(3.71m);
            await EverythingMatchesAsync(s);
        });
    }

    [Fact]
    public async Task Changing_only_the_status_recalculates_as_a_full_change_does()
    {
        var tenant = await NewTenantAsync("trig-status-only");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            // The same shut-in as the test above, made by someone who may only change status: the same shares.
            using (Permissions.Deny(WellheadDynamics.WellStrap.Permissions.WellStrapPermissions.Wells.Edit))
            {
                await Wells.ChangeStatusAsync(s.One.WellId, s.One.Id, new ChangeStatusDto { EffectiveDate = Assign(s, 4).EffectiveDate, StatusId = s.B.ShutIn });
            }

            (await OilAsync(5, s.One))[0].ShouldBe(4.20m);
            (await OilAsync(4, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 0m, 3.71m, 21.99m });
            await EverythingMatchesAsync(s);
        });
    }

    [Fact]
    public async Task Deleting_a_well_recalculates_its_battery()
    {
        var tenant = await NewTenantAsync("trig-delete");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            await Wells.DeleteAsync(s.Three.WellId);

            (await OilAsync(4, s.One, s.Two))!.ShouldBe(new decimal?[] { 14.79m, 10.91m });
            (await BatteryDayAsync(s.B.BatteryId, 4))!.Participants.ShouldBe(2);
            (await GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<WellDailyAllocation, Guid>>()
                .GetListAsync(x => x.CompletionId == s.Three.Id)).ShouldBeEmpty();
            await EverythingMatchesAsync(s);
        });
    }

    [Fact]
    public async Task A_late_test_or_change_does_not_touch_a_closed_day_but_a_changed_figure_does()
    {
        var tenant = await NewTenantAsync("trig-closed");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await CloseAsync(s.B.BatteryId, 4);

            await TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(3), Oil = 8.50m });
            await Tests.SetAsync(s.Two, Day(6), new WellTestValues(Oil: 9.90m), true);
            await GetRequiredService<AllocationTriggers>().TestChangedAsync(s.Two, Day(6));
            await Wells.RecordChangeAsync(s.Three.WellId, s.Three.Id, Assign(s, 5, statusId: s.B.ShutIn));

            // Days 6 to 4 are closed and stay exactly as they were shared out.
            foreach (var closed in new[] { 6, 5, 4 })
            {
                (await OilAsync(closed, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 4.20m, 3.10m, 18.40m });
            }

            // Day 3 is open: well 1 on 8.50, well 2 on 9.90, well 3 shut in.
            (await OilAsync(3, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 11.87m, 13.83m, 0m });
            await EverythingMatchesAsync(s);

            // Someone allowed to change a closed day corrects its figure: that day is shared out again, as
            // things now stand, so that its wells still add up to it. The other closed days stay.
            await DirectAsync(s.B.BatteryId, 5, 30, 0, 0);
            (await OilAsync(5, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 8.94m, 21.06m, 0m });
            (await OilAsync(6, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 4.20m, 3.10m, 18.40m });
            (await OilAsync(4, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 4.20m, 3.10m, 18.40m });
            await AllocatedDaysThatAddUpAsync(s.B.BatteryId);
        });
    }

    [Fact]
    public async Task Changing_what_a_status_or_class_means_recalculates_every_battery()
    {
        var tenant = await NewTenantAsync("trig-flags");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var lists = GetRequiredService<IListsAppService>();
            await Wells.RecordChangeAsync(s.One.WellId, s.One.Id, Assign(s, 4, statusId: s.B.ShutIn));
            (await BatteryDayAsync(s.B.BatteryId, 4))!.Participants.ShouldBe(3);

            var shutIn = (await lists.GetStatusesAsync()).Items.Single(x => x.Id == s.B.ShutIn);
            SaveCompletionStatusDto Status(bool producing, bool include) => new()
            {
                Code = shutIn.Code, Name = shutIn.Name, IsActive = true, SortOrder = shutIn.SortOrder, IsProducing = producing,
                IncludeInAllocation = include
            };

            // Left out of allocation: the shut-in well is no longer listed.
            await lists.UpdateStatusAsync(shutIn.Id, Status(false, false));
            (await BatteryDayAsync(s.B.BatteryId, 4))!.Participants.ShouldBe(2);
            (await WellDayAsync(s.One, 4)).ShouldBeNull();
            await EverythingMatchesAsync(s);

            // Called a producing status: the well shares again.
            await lists.UpdateStatusAsync(shutIn.Id, Status(true, true));
            (await OilAsync(4, s.One))[0].ShouldBe(4.20m);
            await EverythingMatchesAsync(s);

            // The oil class no longer counts as producing: nobody takes part.
            var oil = (await lists.GetClassesAsync()).Items.Single(x => x.Id == s.B.Oil);
            await lists.UpdateClassAsync(oil.Id, new SaveCompletionClassDto
            {
                Code = oil.Code, Name = oil.Name, IsActive = true, SortOrder = oil.SortOrder, IsProducing = false, IsInjection = false
            });
            var day = (await BatteryDayAsync(s.B.BatteryId, 4))!;
            (day.Participants, day.OilStatus).ShouldBe((0, AllocationStatus.NoProducingWell));
            await EverythingMatchesAsync(s);

            // A change that touches neither flag works nothing out again (and so cannot disturb a closed day).
            await lists.UpdateClassAsync(oil.Id, new SaveCompletionClassDto
            {
                Code = oil.Code, Name = "Oil well", IsActive = true, SortOrder = oil.SortOrder, IsProducing = false, IsInjection = false
            });
            await EverythingMatchesAsync(s);
        });
    }

    [Fact]
    public async Task The_gauging_recalculation_recalculates_allocations_too()
    {
        var tenant = await NewTenantAsync("trig-recalc");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            // Allocation rows lost behind the product's back come back with the battery's recalculation.
            var rows = GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<WellDailyAllocation, Guid>>();
            await rows.DeleteAsync(x => x.BatteryId == s.B.BatteryId, autoSave: true);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeFalse();

            await Gauging.RecalculateAsync(s.B.BatteryId);

            (await OilAsync(4, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 4.20m, 3.10m, 18.40m });
            await EverythingMatchesAsync(s);
        });
    }
}
