using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.JobCosts;

public class JobCostsAccessTests : JobCostTestBase
{
    private const string See = WellStrapPermissions.JobCosts.Default;
    private const string Edit = WellStrapPermissions.JobCosts.Edit;

    private static Task DeniedAsync(Func<Task> call) => Should.ThrowAsync<AbpAuthorizationException>(call);

    [Fact]
    public async Task Without_job_costs_nothing_here_answers_and_an_event_carries_no_amount()
    {
        var tenant = await NewTenantAsync("jca-none");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var wellId = (await AddWellAsync(b, "1")).well.Id;
            var job = await MockupJobAsync(wellId);
            var lineId = (await Service.GetAsync(job.EventId)).Days[0].Lines[0].Id;
            var cost = await CostAsync("Rods", 5);

            using (Permissions.Deny(See, Edit))
            {
                await DeniedAsync(() => Service.GetAsync(job.EventId));
                await DeniedAsync(() => Service.GetForWellAsync(wellId));
                await DeniedAsync(() => Service.AddCostAsync(job.EventId, job.Day1, cost));
                await DeniedAsync(() => Service.UpdateCostAsync(job.EventId, lineId, cost));
                await DeniedAsync(() => Service.DeleteCostAsync(job.EventId, lineId));
                await DeniedAsync(() => Service.CopyDayAsync(job.EventId, job.Day2, job.Day1));
                await DeniedAsync(() => Service.SetAfeAsync(job.EventId, new SetAfeDto { AfeNumber = "X" }));

                // The number is a reference and is seen with Wells; the amount is not there to be seen.
                (await EventService.GetAsync(job.EventId)).AfeNumber.ShouldBe("W-2611");
            }

            // All of it also needs Wells: job costs alone open nothing.
            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await DeniedAsync(() => Service.GetAsync(job.EventId));
                await DeniedAsync(() => Service.GetForWellAsync(wellId));
                await DeniedAsync(() => Service.AddCostAsync(job.EventId, job.Day1, cost));
                await DeniedAsync(() => Service.SetAfeAsync(job.EventId, new SetAfeDto { AfeNumber = "X" }));
            }

            // Seeing is not changing.
            using (Permissions.Deny(Edit))
            {
                (await Service.GetAsync(job.EventId)).Spent.ShouldBe(13620m);
                (await Service.GetForWellAsync(wellId)).Items.Single().Total.ShouldBe(13620m);
                await DeniedAsync(() => Service.AddCostAsync(job.EventId, job.Day1, cost));
                await DeniedAsync(() => Service.UpdateCostAsync(job.EventId, lineId, cost));
                await DeniedAsync(() => Service.DeleteCostAsync(job.EventId, lineId));
                await DeniedAsync(() => Service.CopyDayAsync(job.EventId, job.Day2, job.Day1));
                await DeniedAsync(() => Service.SetAfeAsync(job.EventId, new SetAfeDto { AfeNumber = "X" }));
            }

            // Keeping the costs does not need the right to change the well's records, and gives none.
            using (Permissions.Deny(WellStrapPermissions.Wells.Edit, WellStrapPermissions.Wells.Delete, WellStrapPermissions.Wells.FieldEntry))
            {
                (await Service.AddCostAsync(job.EventId, job.Day1, cost)).Spent.ShouldBe(13625m);
                (await Service.SetAfeAsync(job.EventId, new SetAfeDto { AfeNumber = "W-2611", AfeAmount = 30000m })).AfeAmount.ShouldBe(30000m);
                await DeniedAsync(() => EventService.UpdateAsync(job.EventId, new SaveWellEventDto { Category = WellEventCategory.Subsurface, Summary = "x", ExpenseClass = ExpenseClass.Capital }));
            }

            // The expense class is not money: Edit wells sets it, with or without job costs. It leaves the AFE alone.
            using (Permissions.Deny(See, Edit))
            {
                var e = await EventService.UpdateAsync(job.EventId, new SaveWellEventDto { Category = WellEventCategory.Subsurface, Summary = "Pump change", ExpenseClass = ExpenseClass.Capital });
                (e.ExpenseClass, e.AfeNumber).ShouldBe((ExpenseClass.Capital, "W-2611"));
            }

            (await Service.GetAsync(job.EventId)).AfeAmount.ShouldBe(30000m);
        });
    }

    /// <summary>What the event service sends has nowhere to put money, whoever asks.</summary>
    [Fact]
    public void No_event_dto_has_an_amount()
    {
        var types = typeof(IWellEventsAppService).GetMethods()
            .SelectMany(x => x.GetParameters().Select(p => p.ParameterType).Append(x.ReturnType))
            .SelectMany(Unwrap).Distinct().ToList();
        types.ShouldContain(typeof(WellEventDetailDto));
        types.ShouldContain(typeof(WellEventDayDto));
        var money = types.SelectMany(x => x.GetProperties().Select(p => $"{x.Name}.{p.Name}"))
            .Where(x => new[] { "Amount", "Cost", "Spent", "Total", "Budget", "Remaining" }.Any(word => x.Split('.')[1].Contains(word) && !x.EndsWith(".TotalCount") && !x.EndsWith(".TotalDepthDate")));
        money.ShouldBeEmpty();
    }

    private static System.Collections.Generic.IEnumerable<Type> Unwrap(Type type)
    {
        if (type.IsGenericType)
        {
            return type.GetGenericArguments().SelectMany(Unwrap).Concat(type.Namespace!.StartsWith("WellheadDynamics") ? new[] { type } : Type.EmptyTypes);
        }

        if (!type.IsClass || type == typeof(string) || !type.Namespace!.StartsWith("WellheadDynamics"))
        {
            return Type.EmptyTypes;
        }

        return new[] { type }.Concat(type.GetProperties().Where(p => p.PropertyType != type).SelectMany(p => Unwrap(p.PropertyType)));
    }

    [Fact]
    public async Task A_day_or_an_event_with_costs_goes_only_with_edit_job_costs()
    {
        var tenant = await NewTenantAsync("jca-delete");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var job = await MockupJobAsync((await AddWellAsync(b, "1")).well.Id);

            using (Permissions.Deny(Edit))
            {
                var refused = await Should.ThrowAsync<BusinessException>(() => EventService.DeleteDayAsync(job.EventId, job.Day1));
                (refused.Code, refused.Data["Count"]).ShouldBe(("WellStrap:JobCosts:DayHasCosts", (object)5));
                refused = await Should.ThrowAsync<BusinessException>(() => EventService.DeleteAsync(job.EventId));
                (refused.Code, refused.Data["Count"]).ShouldBe(("WellStrap:JobCosts:EventHasCosts", (object)9));
            }

            // Field entry alone never deletes an event that has costs, even holding the job costs rights.
            using (Permissions.Deny(WellStrapPermissions.Wells.Delete))
            {
                await DeniedAsync(() => EventService.DeleteAsync(job.EventId));
            }

            (await EventService.DeleteDayAsync(job.EventId, job.Day1)).Days.Single().Id.ShouldBe(job.Day2);
            (await Service.GetAsync(job.EventId)).Spent.ShouldBe(1225m);
            await EventService.DeleteAsync(job.EventId);
            (await GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<EventCost, Guid>>().GetCountAsync()).ShouldBe(0);
        });
    }

    [Fact]
    public async Task A_limited_user_has_costs_only_on_their_wells_and_an_afe_of_only_their_events()
    {
        var tenant = await NewTenantAsync("jca-limited");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var near = (await AddWellAsync(b, "1")).well.Id;
            var far = (await AddWellAsync(b, "1", On(b, b.Active, place: 2), leaseId: b.Lease2Id)).well.Id;
            var mine = await MockupJobAsync(near);
            var alsoMine = await JobAsync(near, "Hot oil", "w-2611", 15000m);
            await Service.AddCostAsync(alsoMine.EventId, alsoMine.Day1, await CostAsync("Hot oil", 900m));
            var theirs = await JobAsync(far, "Tubing leak", "W-2611", 60000m);
            var theirLine = (await Service.AddCostAsync(theirs.EventId, theirs.Day1, await CostAsync("Tubing", 8320m))).Days[0].Lines.Single().Id;
            var cost = await CostAsync("Rods", 5);
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));

            await AsUserAsync(user, async () =>
            {
                var costs = await Service.GetAsync(mine.EventId);
                // Neither the spending nor the larger budget of the event they cannot see.
                (costs.SharedAfe!.EventCount, costs.SharedAfe.Spent, costs.SharedAfe.Budget, costs.SharedAfe.OfVisibleOnly).ShouldBe((2, 14520m, 28000m, true));

                async Task NotFoundAsync(Func<Task> call, Guid id) => (await Should.ThrowAsync<EntityNotFoundException>(call)).Id.ShouldBe(id);
                await NotFoundAsync(() => Service.GetAsync(theirs.EventId), theirs.EventId);
                await NotFoundAsync(() => Service.GetForWellAsync(far), far);
                await NotFoundAsync(() => Service.AddCostAsync(theirs.EventId, theirs.Day1, cost), theirs.EventId);
                await NotFoundAsync(() => Service.UpdateCostAsync(theirs.EventId, theirLine, cost), theirs.EventId);
                await NotFoundAsync(() => Service.DeleteCostAsync(theirs.EventId, theirLine), theirs.EventId);
                await NotFoundAsync(() => Service.CopyDayAsync(theirs.EventId, theirs.Day2, theirs.Day1), theirs.EventId);
                await NotFoundAsync(() => Service.SetAfeAsync(theirs.EventId, new SetAfeDto { AfeNumber = "X" }), theirs.EventId);

                // Ids sent by hand: someone else's line or day through one's own event.
                await NotFoundAsync(() => Service.UpdateCostAsync(mine.EventId, theirLine, cost), theirLine);
                await NotFoundAsync(() => Service.DeleteCostAsync(mine.EventId, theirLine), theirLine);
                (await Should.ThrowAsync<BusinessException>(() => Service.AddCostAsync(mine.EventId, theirs.Day1, cost))).Code.ShouldBe("WellStrap:JobCosts:DayNotOfEvent");
                (await Should.ThrowAsync<BusinessException>(() => Service.CopyDayAsync(mine.EventId, mine.Day1, theirs.Day1))).Code.ShouldBe("WellStrap:JobCosts:DayNotOfEvent");
            });

            (await Service.GetAsync(theirs.EventId)).Spent.ShouldBe(8320m);
            (await Service.GetAsync(mine.EventId)).SharedAfe!.Budget.ShouldBe(60000m);
        });
    }
}
