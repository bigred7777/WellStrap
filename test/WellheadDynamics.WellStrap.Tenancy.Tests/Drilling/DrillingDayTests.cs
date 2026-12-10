using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Drilling;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Drilling;

public class DrillingDayTests : DrillingTestBase
{
    private static SaveDrillingDayDto Figures(decimal? depth, Action<SaveDrillingDayDto>? change = null)
    {
        var dto = new SaveDrillingDayDto { StartTime = new TimeOnly(6, 0), Depth = depth };
        change?.Invoke(dto);
        return dto;
    }

    [Fact]
    public async Task A_day_keeps_its_figures_and_mud_check()
    {
        var tenant = await NewTenantAsync("drl-day");
        Rig r = null!;
        await InTenantAsync(tenant, async () =>
        {
            r = await SeedJobAsync();
            var blank = await Drilling.GetDayAsync(r.EventId, r.Days[1]);
            (blank.Number, blank.Date, blank.StartTime, blank.Depth, blank.PreviousDayId, blank.NextDayId).ShouldBe((2, March(3), new TimeOnly(6, 0), null, r.Days[0], r.Days[2]));
            (blank.WellName, blank.EventSummary, blank.Rig, blank.Contractor, blank.Supervisor).ShouldBe(("Arroyo State # 9", "Drill new well", "Rig 14", "Llano Drilling", "R. Castellanos"));

            await Drilling.UpdateDayAsync(r.EventId, r.Days[1], new SaveDrillingDayDto
            {
                StartTime = new TimeOnly(6, 0), Depth = 1850, TrueVerticalDepth = 1849.5m, PresentOperations = " Circulating ", MudType = "Fresh water gel",
                MudWeight = 8.8m, Viscosity = 34, PlasticViscosity = 7, YieldPoint = 10, WaterLoss = 9.5m, Chlorides = 1800, Solids = 5.5m, Comments = " Screens changed. "
            });
        });

        await InTenantAsync(tenant, async () =>
        {
            var day = await Drilling.GetDayAsync(r.EventId, r.Days[1]);
            (day.Depth, day.TrueVerticalDepth, day.PresentOperations, day.MudType, day.MudWeight, day.Viscosity).ShouldBe((1850m, 1849.5m, "Circulating", "Fresh water gel", 8.8m, 34m));
            (day.PlasticViscosity, day.YieldPoint, day.WaterLoss, day.Chlorides, day.Solids, day.Comments).ShouldBe((7m, 10m, 9.5m, 1800m, 5.5m, "Screens changed."));
        });
    }

    [Fact]
    public async Task A_day_of_a_workover_refuses_drilling_figures()
    {
        var tenant = await NewTenantAsync("drl-day-workover");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = (await AddWellAsync(b, "1")).well;
            var job = await JobAsync(well.Id);

            await RefusedAsync("NotADrillingEvent", () => Drilling.GetAsync(job.EventId));
            await RefusedAsync("NotADrillingEvent", () => Drilling.GetDayAsync(job.EventId, job.Day1));
            await RefusedAsync("NotADrillingEvent", () => Drilling.UpdateDayAsync(job.EventId, job.Day1, Figures(100)));
            await RefusedAsync("NotADrillingEvent", async () => await Drilling.AddLineAsync(job.EventId, job.Day1, await LineAsync("14:30")));
            await RefusedAsync("NotADrillingEvent", () => Drilling.AddBitAsync(job.EventId, Bit(1)));
        });
    }

    [Fact]
    public async Task Figures_are_checked()
    {
        var tenant = await NewTenantAsync("drl-day-check");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            Task Save(Action<SaveDrillingDayDto> change) => Drilling.UpdateDayAsync(r.EventId, r.Days[0], Figures(420, change));

            await RefusedAsync("OutOfRange", () => Save(x => x.Depth = 40000.1m));
            await RefusedAsync("OutOfRange", () => Save(x => x.Depth = -1));
            await RefusedAsync("TooFine", () => Save(x => x.Depth = 420.25m));
            await RefusedAsync("OutOfRange", () => Save(x => x.MudWeight = 25.01m));
            await RefusedAsync("TooFine", () => Save(x => x.MudWeight = 9.125m));
            await RefusedAsync("OutOfRange", () => Save(x => x.Solids = 100.5m));
            await RefusedAsync("OutOfRange", () => Save(x => x.Chlorides = 300001));
            await RefusedAsync("OffTheQuarterHour", () => Save(x => x.StartTime = new TimeOnly(6, 10)));
            (await Drilling.GetDayAsync(r.EventId, r.Days[0])).Depth.ShouldBeNull();
        });
    }

    [Fact]
    public async Task Made_today_and_day_numbers_follow_date_order_when_a_day_is_added_in_between()
    {
        var tenant = await NewTenantAsync("drl-day-made");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = (await AddWellAsync(b, "9")).well;
            var eventId = await DrillingEventAsync(well, 2, 5);
            var days = (await EventService.GetAsync(eventId)).Days;
            await Drilling.UpdateDayAsync(eventId, days[0].Id, Figures(420));
            await Drilling.UpdateDayAsync(eventId, days[1].Id, Figures(3460, x => { x.MudWeight = 9.0m; x.PresentOperations = "Drilling"; }));

            var page = await Drilling.GetAsync(eventId);
            page.Days.Select(x => (x.Number, x.Date, x.DaysFromSpud, x.Depth, x.Made)).ShouldBe(new[]
            {
                (1, March(2), 0, (decimal?)420m, (decimal?)null), (2, March(5), 3, 3460m, 3040m)
            });
            (page.Days[1].MudWeight, page.Days[1].PresentOperations, page.ProposedDepth).ShouldBe((9.0m, "Drilling", 8400m));

            // A day entered late takes its place, and the days after it are counted again.
            var added = (await EventService.AddDayAsync(eventId, new SaveWellEventDayDto { WorkDate = March(3) })).Days.Single(x => x.WorkDate == March(3));
            await Drilling.UpdateDayAsync(eventId, added.Id, Figures(1850));
            await Drilling.AddBitAsync(eventId, Bit(1, depthIn: 60));
            page = await Drilling.GetAsync(eventId);
            page.Days.Select(x => (x.Number, x.Depth, x.Made)).ShouldBe(new[] { (1, (decimal?)420m, (decimal?)360m), (2, 1850m, 1430m), (3, 3460m, 1610m) });
            (await Drilling.GetDayAsync(eventId, days[1].Id)).Number.ShouldBe(3);

            // With a spud date on the wellbore, days are counted from it.
            var wells = GetRequiredService<IWellsAppService>();
            await wells.UpdateWellboreAsync(well.Id, well.Wellbores.Single().Id, new SaveWellboreDto { SpudDate = March(1) });
            (await Drilling.GetAsync(eventId)).Days.Select(x => x.DaysFromSpud).ShouldBe(new[] { 1, 2, 4 });
        });
    }

    [Fact]
    public async Task Removing_a_day_or_the_job_removes_its_drilling_records()
    {
        var tenant = await NewTenantAsync("drl-day-remove");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            await Drilling.UpdateDayAsync(r.EventId, r.Days[0], Figures(420));
            await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("14:30"));
            var bit = (await Drilling.AddBitAsync(r.EventId, Bit(1))).Bits.Single().Id;
            await Drilling.AddRunAsync(r.EventId, r.Days[0], new SaveBitRunDto { BitId = bit, Hours = 8, Feet = 420 });
            await Drilling.AddRunAsync(r.EventId, r.Days[1], new SaveBitRunDto { BitId = bit, Hours = 8, Feet = 420 });

            await EventService.DeleteDayAsync(r.EventId, r.Days[0]);
            (await StoredAsync<DrillingDay>(x => true)).ShouldBeEmpty();
            (await StoredAsync<DrillingTimeLine>(x => true)).ShouldBeEmpty();
            (await StoredAsync<BitRun>(x => true)).Count.ShouldBe(1);

            await EventService.DeleteAsync(r.EventId);
            (await StoredAsync<BitRun>(x => true)).ShouldBeEmpty();
            (await StoredAsync<DrillBit>(x => true)).ShouldBeEmpty();
            (await StoredAsync<DrillingJob>(x => true)).ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Deleting_the_well_or_the_wellbore_leaves_no_drilling_record()
    {
        var tenant = await NewTenantAsync("drl-day-well");
        await InTenantAsync(tenant, async () =>
        {
            var wells = GetRequiredService<IWellsAppService>();
            var r = await SeedJobAsync();
            async Task FillAsync(Guid eventId, Guid dayId)
            {
                await Drilling.UpdateDayAsync(eventId, dayId, Figures(420));
                await Drilling.AddLineAsync(eventId, dayId, await LineAsync("14:30"));
                var bit = (await Drilling.AddBitAsync(eventId, Bit(1))).Bits.Single().Id;
                await Drilling.AddRunAsync(eventId, dayId, new SaveBitRunDto { BitId = bit, Hours = 8 });
            }

            async Task NothingLeftAsync()
            {
                (await StoredAsync<DrillingDay>(x => true)).ShouldBeEmpty();
                (await StoredAsync<DrillingTimeLine>(x => true)).ShouldBeEmpty();
                (await StoredAsync<BitRun>(x => true)).ShouldBeEmpty();
                (await StoredAsync<DrillBit>(x => true)).ShouldBeEmpty();
                (await StoredAsync<DrillingJob>(x => true)).ShouldBeEmpty();
            }

            var sidetrack = (await wells.AddWellboreAsync(r.Well.Id, new SaveWellboreDto { Name = "ST1" })).Wellbores.Single(x => x.Number == 2).Id;
            var onSidetrack = await EventService.CreateAsync(r.Well.Id, new SaveWellEventDto
            {
                Category = WellEventCategory.Drilling, Summary = "Sidetrack", Drilling = new SaveDrillingJobDto { WellboreId = sidetrack }
            });
            var day = (await EventService.AddDayAsync(onSidetrack.Id, new SaveWellEventDayDto { WorkDate = March(20) })).Days.Single().Id;
            await FillAsync(onSidetrack.Id, day);
            await wells.DeleteWellboreAsync(r.Well.Id, sidetrack);
            await NothingLeftAsync_ExceptFirstJob();

            await FillAsync(r.EventId, r.Days[0]);
            await wells.DeleteAsync(r.Well.Id);
            await NothingLeftAsync();

            async Task NothingLeftAsync_ExceptFirstJob()
            {
                (await StoredAsync<DrillingDay>(x => true)).ShouldBeEmpty();
                (await StoredAsync<DrillBit>(x => true)).ShouldBeEmpty();
                (await StoredAsync<DrillingJob>(x => true)).Single().WellEventId.ShouldBe(r.EventId);
                (await StoredAsync<WellEvent>(x => x.Id == onSidetrack.Id)).ShouldBeEmpty();
            }
        });
    }

    [Fact]
    public async Task An_event_with_drilling_records_cannot_change_category()
    {
        var tenant = await NewTenantAsync("drl-day-category");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            var bit = (await Drilling.AddBitAsync(r.EventId, Bit(1))).Bits.Single().Id;
            var workover = new SaveWellEventDto { Category = WellEventCategory.Subsurface, Summary = "Not drilling" };
            await RefusedAsync("CategoryFixed", () => EventService.UpdateAsync(r.EventId, workover));

            await Drilling.DeleteBitAsync(r.EventId, bit);
            await Drilling.UpdateDayAsync(r.EventId, r.Days[0], Figures(420));
            await RefusedAsync("CategoryFixed", () => EventService.UpdateAsync(r.EventId, workover));
        });
    }

    [Fact]
    public async Task Amounts_are_in_the_answer_only_for_a_holder_of_job_costs()
    {
        var tenant = await NewTenantAsync("drl-day-costs");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            var casing = await Lists.CreateExpenseItemAsync(new SaveExpenseItemDto { Name = "Casing", DrillingClass = DrillingClass.TangibleDrilling });
            var rig = await Lists.CreateExpenseItemAsync(new SaveExpenseItemDto { Name = "Rig day rate", DrillingClass = DrillingClass.IntangibleDrilling });
            var company = await Lists.CreateServiceCompanyAsync(new SaveServiceCompanyDto { Name = "Llano Drilling" });
            await Service.AddCostAsync(r.EventId, r.Days[0], new SaveCostDto { ExpenseItemId = rig.Id, Amount = 18500, ServiceCompanyId = company.Id });
            await Service.AddCostAsync(r.EventId, r.Days[1], new SaveCostDto { ExpenseItemId = rig.Id, Amount = 18500 });
            await Service.AddCostAsync(r.EventId, r.Days[1], new SaveCostDto { ExpenseItemId = casing.Id, Amount = 42000.50m });
            await Service.AddCostAsync(r.EventId, r.Days[1], await CostAsync("Trucking", 650));

            var page = await Drilling.GetAsync(r.EventId);
            page.Days.Select(x => (x.Cost, x.CostToDate)).ShouldBe(new[] { ((decimal?)18500m, (decimal?)18500m), (61150.50m, 79650.50m), (0m, 79650.50m) });
            page.CostsByClass!.Select(x => (x.Class, x.Amount)).ShouldBe(new[]
            {
                ((DrillingClass?)DrillingClass.IntangibleDrilling, 37000m), (DrillingClass.TangibleDrilling, 42000.50m), (null, 650m)
            });

            var day = await Drilling.GetDayAsync(r.EventId, r.Days[1]);
            (day.CostToday, day.CostToDate).ShouldBe((61150.50m, 79650.50m));
            day.CostsToday!.Select(x => (x.ExpenseItemName, x.Amount)).ShouldBe(new[] { ("Casing", 42000.50m), ("Rig day rate", 18500m), ("Trucking", 650m) });
            (await Drilling.GetDayAsync(r.EventId, r.Days[0])).CostsToday!.Single().ServiceCompanyName.ShouldBe("Llano Drilling");

            using (Permissions.Deny(WellStrapPermissions.JobCosts.Default, WellStrapPermissions.JobCosts.Edit))
            {
                page = await Drilling.GetAsync(r.EventId);
                page.CostsByClass.ShouldBeNull();
                page.Days.ShouldAllBe(x => x.Cost == null && x.CostToDate == null);
                day = await Drilling.GetDayAsync(r.EventId, r.Days[1]);
                (day.CostsToday, day.CostToday, day.CostToDate).ShouldBe((null, null, null));
            }
        });
    }

    [Fact]
    public async Task Changing_needs_edit_wells_and_seeing_needs_wells()
    {
        var tenant = await NewTenantAsync("drl-day-perm");
        await InTenantAsync(tenant, async () =>
        {
            var r = await SeedJobAsync();
            var bit = (await Drilling.AddBitAsync(r.EventId, Bit(1))).Bits.Single().Id;
            var line = (await Drilling.AddLineAsync(r.EventId, r.Days[0], await LineAsync("14:30"))).Lines.Single().Id;
            var run = (await Drilling.AddRunAsync(r.EventId, r.Days[0], new SaveBitRunDto { BitId = bit, Hours = 8 })).Runs.Single().Id;
            var another = await LineAsync("15:00");
            using (Permissions.Deny(WellStrapPermissions.Wells.Edit))
            {
                (await Drilling.GetAsync(r.EventId)).Bits.Count.ShouldBe(1);
                (await Drilling.GetDayAsync(r.EventId, r.Days[0])).Lines.Count.ShouldBe(1);
                foreach (var call in new Func<Task>[]
                {
                    () => Drilling.UpdateDayAsync(r.EventId, r.Days[0], Figures(1)), () => Drilling.AddLineAsync(r.EventId, r.Days[0], another),
                    () => Drilling.UpdateLineAsync(r.EventId, line, another), () => Drilling.DeleteLineAsync(r.EventId, line),
                    () => Drilling.AddBitAsync(r.EventId, Bit(2)), () => Drilling.UpdateBitAsync(r.EventId, bit, Bit(1)), () => Drilling.DeleteBitAsync(r.EventId, bit),
                    () => Drilling.AddRunAsync(r.EventId, r.Days[1], new SaveBitRunDto { BitId = bit }),
                    () => Drilling.UpdateRunAsync(r.EventId, run, new SaveBitRunDto { BitId = bit }), () => Drilling.DeleteRunAsync(r.EventId, run)
                })
                {
                    await Should.ThrowAsync<AbpAuthorizationException>(call);
                }
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Drilling.GetAsync(r.EventId));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Drilling.GetDayAsync(r.EventId, r.Days[0]));
            }
        });
    }

    [Fact]
    public async Task A_limited_user_and_ids_sent_by_hand_reach_nothing_outside()
    {
        var tenant = await NewTenantAsync("drl-day-limit");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var near = (await AddWellAsync(b, "1")).well;
            var far = (await AddWellAsync(b, "1", On(b, b.Active, place: 2), leaseId: b.Lease2Id)).well;
            var mine = await DrillingEventAsync(near, 2);
            var theirs = await DrillingEventAsync(far, 2);
            var myDay = (await EventService.GetAsync(mine)).Days.Single().Id;
            var theirDay = (await EventService.GetAsync(theirs)).Days.Single().Id;
            var theirBit = (await Drilling.AddBitAsync(theirs, Bit(1))).Bits.Single().Id;
            var theirLine = (await Drilling.AddLineAsync(theirs, theirDay, await LineAsync("14:30"))).Lines.Single().Id;
            var theirRun = (await Drilling.AddRunAsync(theirs, theirDay, new SaveBitRunDto { BitId = theirBit, Hours = 8 })).Runs.Single().Id;
            var line = await LineAsync("15:00");
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));

            await AsUserAsync(user, async () =>
            {
                (await Drilling.GetAsync(mine)).Days.Count.ShouldBe(1);
                async Task NotFoundAsync(Func<Task> call) => await Should.ThrowAsync<EntityNotFoundException>(call);
                await NotFoundAsync(() => Drilling.GetAsync(theirs));
                await NotFoundAsync(() => Drilling.GetDayAsync(theirs, theirDay));
                await NotFoundAsync(() => Drilling.AddBitAsync(theirs, Bit(2)));

                // Their ids through an event of mine.
                await NotFoundAsync(() => Drilling.GetDayAsync(mine, theirDay));
                await NotFoundAsync(() => Drilling.UpdateDayAsync(mine, theirDay, Figures(1)));
                await NotFoundAsync(() => Drilling.AddLineAsync(mine, theirDay, line));
                await NotFoundAsync(() => Drilling.UpdateLineAsync(mine, theirLine, line));
                await NotFoundAsync(() => Drilling.DeleteLineAsync(mine, theirLine));
                await NotFoundAsync(() => Drilling.UpdateBitAsync(mine, theirBit, Bit(1)));
                await NotFoundAsync(() => Drilling.DeleteBitAsync(mine, theirBit));
                await NotFoundAsync(() => Drilling.UpdateRunAsync(mine, theirRun, new SaveBitRunDto { BitId = theirBit }));
                await NotFoundAsync(() => Drilling.DeleteRunAsync(mine, theirRun));
                await RefusedAsync("UnknownBit", () => Drilling.AddRunAsync(mine, myDay, new SaveBitRunDto { BitId = theirBit, Hours = 1 }));
            });

            (await StoredAsync<DrillingTimeLine>(x => true)).Count.ShouldBe(1);
            (await StoredAsync<BitRun>(x => true)).Count.ShouldBe(1);
        });
    }
}
