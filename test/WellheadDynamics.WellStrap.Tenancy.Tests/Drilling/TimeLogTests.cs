using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using WellheadDynamics.WellStrap.Drilling;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Drilling;

public class TimeLogTests : DrillingTestBase
{
    private static TimeOnly T(string clock) => TimeOnly.Parse(clock);

    [Fact]
    public async Task A_day_keyed_line_by_line_runs_past_midnight_and_sets_the_days_hours()
    {
        var tenant = await NewTenantAsync("drl-log");
        Rig r = null!;
        await InTenantAsync(tenant, async () =>
        {
            r = await SeedJobAsync();
            DrillingDayPageDto day = null!;
            foreach (var (to, operation, depth) in new (string, string, decimal?)[]
            {
                ("14:30", "Drilling", 4210), ("15:00", "Surveying", null), ("23:00", "Drilling", 4790), ("23:30", "Rig service", null),
                ("05:30", "Drilling", 5120), ("06:00", "Circulating", null)
            })
            {
                day = await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync(to, operation, $" {operation} to {to} ", depth));
            }

            day.Lines.Select(x => (x.From, x.To, x.IsNextDay, x.Hours, x.OperationName)).ShouldBe(new[]
            {
                (T("06:00"), T("14:30"), false, 8.5m, "Drilling"), (T("14:30"), T("15:00"), false, 0.5m, "Surveying"),
                (T("15:00"), T("23:00"), false, 8m, "Drilling"), (T("23:00"), T("23:30"), false, 0.5m, "Rig service"),
                (T("23:30"), T("05:30"), true, 6m, "Drilling"), (T("05:30"), T("06:00"), true, 0.5m, "Circulating")
            });
            (day.LogHours, day.Hours, day.Lines[0].Description, day.Lines[0].Depth).ShouldBe((24.0m, 24.0m, "Drilling to 14:30", 4210m));

            await RefusedAsync("SameEndTime", async () => await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("23:00")));
        });

        await InTenantAsync(tenant, async () =>
        {
            (await EventService.GetAsync(r.EventId)).Days[0].Hours.ShouldBe(24.0m);
            (await Drilling.GetAsync(r.EventId)).Days[0].Hours.ShouldBe(24.0m);
        });
    }

    [Fact]
    public async Task Hours_typed_on_the_days_own_dialog_give_way_to_the_log_once_it_has_a_line()
    {
        var tenant = await NewTenantAsync("drl-log-typed");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            // With no log, the hours typed are the day's hours.
            (await EventService.UpdateDayAsync(r.EventId, r.Days[0], new SaveWellEventDayDto { WorkDate = March(2), Hours = 10, Narrative = "Rigging up" }))
                .Days[0].Hours.ShouldBe(10m);

            await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("14:30"));
            var saved = await EventService.UpdateDayAsync(r.EventId, r.Days[0], new SaveWellEventDayDto { WorkDate = March(2), Hours = 3, Narrative = "Drilling ahead" });
            (saved.Days[0].Hours, saved.Days[0].Narrative).ShouldBe((8.5m, "Drilling ahead"));
            (await Drilling.GetDayAsync(r.EventId, r.Days[0])).Hours.ShouldBe(8.5m);
        });
    }

    [Fact]
    public async Task Lines_sent_out_of_order_are_kept_in_order_and_an_edit_moves_a_line()
    {
        var tenant = await NewTenantAsync("drl-log-order");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("23:00", "Tripping"));
            var day = await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("14:30", "Drilling"));
            day.Lines.Select(x => (x.To, x.Hours)).ShouldBe(new[] { (T("14:30"), 8.5m), (T("23:00"), 8.5m) });
            day.Hours.ShouldBe(17m);

            day = await Drilling.UpdateLineAsync(r.EventId, day.Lines[0].Id, await LineAsync("02:00", "Reaming"));
            day.Lines.Select(x => (x.To, x.Hours, x.OperationName, x.IsNextDay)).ShouldBe(new[] { (T("23:00"), 17m, "Tripping", false), (T("02:00"), 3m, "Reaming", true) });
            day.Hours.ShouldBe(20m);

            // A line may keep its own time when it is edited.
            day = await Drilling.UpdateLineAsync(r.EventId, day.Lines[1].Id, await LineAsync("02:00", "Circulating"));
            day.Lines[1].OperationName.ShouldBe("Circulating");
        });
    }

    [Fact]
    public async Task A_time_off_the_quarter_hour_is_refused()
    {
        var tenant = await NewTenantAsync("drl-log-quarter");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            await RefusedAsync("OffTheQuarterHour", async () => await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("14:20")));
            await RefusedAsync("OutOfRange", async () => await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("14:30", depth: 40001)));
            await RefusedAsync("UnknownOperation", () => Drilling.AddLineAsync(r.EventId, r.Days[0], new SaveTimeLineDto { To = T("14:30"), OperationId = Guid.NewGuid() }));
            (await Drilling.GetDayAsync(r.EventId, r.Days[0])).Lines.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Changing_the_start_keeps_clock_times_and_is_refused_when_a_line_would_leave_the_day()
    {
        var tenant = await NewTenantAsync("drl-log-start");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("06:30", "Rig service"));
            await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("05:00", "Drilling"));

            Task Start(string clock) => Drilling.UpdateDayAsync(r.EventId, r.Days[0], new SaveDrillingDayDto { StartTime = T(clock) });
            await RefusedAsync("PastTheDay", () => Start("07:00"));
            await RefusedAsync("PastTheDay", () => Start("04:30"));

            await Start("05:00");
            var day = await Drilling.GetDayAsync(r.EventId, r.Days[0]);
            day.Lines.Select(x => (x.From, x.To, x.Hours, x.IsNextDay)).ShouldBe(new[] { (T("05:00"), T("06:30"), 1.5m, false), (T("06:30"), T("05:00"), 22.5m, true) });
            (day.StartTime, day.Hours).ShouldBe((T("05:00"), 24m));
        });
    }

    [Fact]
    public async Task Deleting_a_line_recounts_and_deleting_the_last_leaves_the_days_hours()
    {
        var tenant = await NewTenantAsync("drl-log-delete");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("14:30"));
            var day = await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("23:00", "Tripping"));
            day = await Drilling.DeleteLineAsync(r.EventId, day.Lines[1].Id);
            (day.Lines.Count, day.Hours).ShouldBe((1, 8.5m));

            day = await Drilling.DeleteLineAsync(r.EventId, day.Lines[0].Id);
            (day.Lines.Count, day.LogHours, day.Hours).ShouldBe((0, null, 8.5m));
        });
    }

    [Fact]
    public async Task An_inactive_operation_cannot_be_picked_but_stays_and_one_in_use_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("drl-log-ops");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            var coring = (await Operations.GetListAsync()).Items.Single(x => x.Name == "Coring");
            var day = await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("14:30", "Coring"));
            (await Operations.GetListAsync()).Items.Single(x => x.Id == coring.Id).InUse.ShouldBeTrue();
            (await Should.ThrowAsync<BusinessException>(() => Operations.DeleteAsync(coring.Id))).Code.ShouldBe("WellStrap:Drilling:OperationInUse");

            await Operations.UpdateAsync(coring.Id, new SaveDrillingOperationDto { Name = "Coring", Code = coring.Code, IsActive = false, SortOrder = coring.SortOrder });
            await RefusedAsync("InactiveOperation", () => Drilling.AddLineAsync(r.EventId, r.Days[0], new SaveTimeLineDto { To = T("15:00"), OperationId = coring.Id }));

            // The line that has it may still be corrected without choosing another.
            day = await Drilling.UpdateLineAsync(r.EventId, day.Lines[0].Id, new SaveTimeLineDto { To = T("14:45"), OperationId = coring.Id, Description = "Core 1" });
            (day.Lines[0].OperationName, day.Lines[0].Description, day.Lines[0].Hours).ShouldBe(("Coring", "Core 1", 8.75m));
        });
    }
}
