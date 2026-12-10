using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Tenancy.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Production;

public class TargetsTests : ReportTestBase
{
    private ITargetsAppService Targets => GetRequiredService<ITargetsAppService>();
    private static DateOnly D(int month, int day, int year = 2026) => new(year, month, day);

    private static SaveTargetDto T(DateOnly from, DateOnly? to = null, decimal? oil = 5.5m, decimal? water = null, decimal? gas = null, string? comment = null) =>
        new() { From = from, To = to, Oil = oil, Water = water, Gas = gas, Comment = comment };

    private async Task RefusedAsync(string code, Func<Task> action) =>
        (await Should.ThrowAsync<BusinessException>(action)).Code.ShouldBe($"WellStrap:Targets:{code}");

    private async Task<(DateOnly From, DateOnly? To)[]> PeriodsAsync(Guid wellId) =>
        (await Targets.GetForWellAsync(wellId)).Items.Select(x => (x.From, x.To)).ToArray();

    [Fact]
    public async Task A_new_target_ends_the_one_before_it()
    {
        var tenant = await NewTenantAsync("tg-cut");
        Guid wellId = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "5");
            wellId = well.Id;

            var first = await Targets.AddToCompletionAsync(completion.Id, T(D(9, 1), oil: 5.5m, water: 17m, gas: 11m, comment: " After the pump change "));
            (first.CompletionId, first.From, first.To, first.Oil, first.Water, first.Gas, first.Comment).ShouldBe((completion.Id, D(9, 1), null, 5.5m, 17m, 11m, "After the pump change"));

            // An open one ends the day before the next starts.
            await Targets.AddToCompletionAsync(completion.Id, T(D(1, 1, 2027), oil: 5.2m));
            (await PeriodsAsync(wellId)).ShouldBe(new (DateOnly, DateOnly?)[] { (D(1, 1, 2027), null), (D(9, 1), D(12, 31)) });

            // So does one with an end that runs past the new start.
            await Targets.AddToCompletionAsync(completion.Id, T(D(1, 1), D(6, 30), oil: 4.8m));
            await Targets.AddToCompletionAsync(completion.Id, T(D(6, 1), D(7, 31), oil: 5m));
            (await PeriodsAsync(wellId)).ShouldBe(new (DateOnly, DateOnly?)[]
            {
                (D(1, 1, 2027), null), (D(9, 1), D(12, 31)), (D(6, 1), D(7, 31)), (D(1, 1), D(5, 31))
            });
        });

        // Newest first, for a later request too.
        await InTenantAsync(tenant, async () => (await PeriodsAsync(wellId)).Length.ShouldBe(4));
    }

    [Fact]
    public async Task A_target_that_would_overlap_a_later_one_is_refused()
    {
        var tenant = await NewTenantAsync("tg-overlap");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var (_, other) = await AddWellAsync(b, "2");
            await Targets.AddToCompletionAsync(completion.Id, T(D(3, 1), D(3, 31)));
            await Targets.AddToCompletionAsync(completion.Id, T(D(9, 1)));

            var refused = await Should.ThrowAsync<BusinessException>(() => Targets.AddToCompletionAsync(completion.Id, T(D(2, 1), D(3, 1))));
            (refused.Code, refused.Data["From"], refused.Data["To"]).ShouldBe(("WellStrap:Targets:Overlaps", (object)"Mar 1, 2026", "Mar 31, 2026"));
            // Open-ended before a later one; and reaching into the open one.
            refused = await Should.ThrowAsync<BusinessException>(() => Targets.AddToCompletionAsync(completion.Id, T(D(4, 1))));
            (refused.Code, refused.Data["From"], refused.Data["To"]).ShouldBe(("WellStrap:Targets:Overlaps", (object)"Sep 1, 2026", "until changed"));
            await RefusedAsync("Overlaps", () => Targets.AddToCompletionAsync(completion.Id, T(D(1, 1), D(12, 31))));
            await RefusedAsync("SameStart", () => Targets.AddToCompletionAsync(completion.Id, T(D(3, 1), D(3, 5))));
            await RefusedAsync("SameStart", () => Targets.AddToCompletionAsync(completion.Id, T(D(9, 1))));

            // Wholly inside an earlier one: that one is cut short, as any earlier one is.
            await Targets.AddToCompletionAsync(completion.Id, T(D(3, 10), D(3, 12)));
            // Up to the day before a later one is fine, and so is another completion.
            await Targets.AddToCompletionAsync(completion.Id, T(D(4, 1), D(8, 31)));
            await Targets.AddToCompletionAsync(other.Id, T(D(1, 1)));
            (await PeriodsAsync(well.Id)).ShouldBe(new (DateOnly, DateOnly?)[] { (D(9, 1), null), (D(4, 1), D(8, 31)), (D(3, 10), D(3, 12)), (D(3, 1), D(3, 9)) });
        });
    }

    [Fact]
    public async Task An_edit_never_moves_onto_a_neighbour_and_a_refused_edit_changes_nothing()
    {
        var tenant = await NewTenantAsync("tg-edit");
        Guid wellId = default, middle = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            wellId = well.Id;
            await Targets.AddToCompletionAsync(completion.Id, T(D(1, 1), D(3, 31)));
            middle = (await Targets.AddToCompletionAsync(completion.Id, T(D(4, 1), D(6, 30), oil: 4m))).Id;
            await Targets.AddToCompletionAsync(completion.Id, T(D(7, 1)));

            // An edit is refused in either direction: it cuts nothing.
            await RefusedAsync("Overlaps", () => Targets.UpdateAsync(middle, T(D(3, 31), D(6, 30), oil: 9m)));
            await RefusedAsync("Overlaps", () => Targets.UpdateAsync(middle, T(D(4, 1), D(7, 1), oil: 9m)));
            await RefusedAsync("Overlaps", () => Targets.UpdateAsync(middle, T(D(4, 1), null, oil: 9m)));
            await RefusedAsync("EndBeforeStart", () => Targets.UpdateAsync(middle, T(D(4, 2), D(4, 1), oil: 9m)));
        });
        await InTenantAsync(tenant, async () =>
        {
            var stored = (await Targets.GetForWellAsync(wellId)).Items.Single(x => x.Id == middle);
            (stored.From, stored.To, stored.Oil).ShouldBe((D(4, 1), D(6, 30), 4m));

            // Its own place, and anything inside it, is fine.
            var changed = await Targets.UpdateAsync(middle, T(D(4, 15), D(6, 15), oil: null, water: 20m, comment: "Water only"));
            (changed.From, changed.To, changed.Oil, changed.Water, changed.Comment).ShouldBe((D(4, 15), D(6, 15), null, 20m, "Water only"));
            await Targets.DeleteAsync(middle);
            (await PeriodsAsync(wellId)).ShouldBe(new (DateOnly, DateOnly?)[] { (D(7, 1), null), (D(1, 1), D(3, 31)) });
        });
    }

    [Fact]
    public async Task Figures_are_checked()
    {
        var tenant = await NewTenantAsync("tg-figures");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (_, completion) = await AddWellAsync(b, "1");
            Task Add(SaveTargetDto dto) => Targets.AddToCompletionAsync(completion.Id, dto);

            await RefusedAsync("NothingGiven", () => Add(T(D(1, 1), oil: null)));
            await RefusedAsync("OutOfRange", () => Add(T(D(1, 1), oil: -0.01m)));
            await RefusedAsync("OutOfRange", () => Add(T(D(1, 1), oil: 1, gas: 1_000_000m)));
            await RefusedAsync("TooFine", () => Add(T(D(1, 1), oil: 1.005m)));
            await RefusedAsync("EndBeforeStart", () => Add(T(D(1, 2), D(1, 1))));

            // Nothing is a target too, a single day is a period, and the largest figure fits.
            await Add(T(D(1, 1), D(1, 1), oil: 0m, water: 999_999.99m));
            await RefusedAsync("UnknownCompletion", () => Targets.AddToCompletionAsync(Guid.NewGuid(), T(D(1, 1))));
        });
    }

    [Fact]
    public void Covering_finds_the_days_target()
    {
        var completion = Guid.NewGuid();
        var targets = new[]
        {
            new ProductionTarget(Guid.NewGuid(), Guid.NewGuid(), completion, new TargetValues(D(1, 1), D(6, 30), 4.8m, 15m, 10m), null),
            new ProductionTarget(Guid.NewGuid(), Guid.NewGuid(), completion, new TargetValues(D(9, 1), null, 5.5m, null, 11m), null)
        };
        TargetReader.Covering(targets, D(1, 1)).ShouldBe(new Volumes(4.8m, 15m, 10m));
        TargetReader.Covering(targets, D(6, 30)).ShouldBe(new Volumes(4.8m, 15m, 10m));
        TargetReader.Covering(targets, D(7, 1)).ShouldBeNull();
        TargetReader.Covering(targets, D(8, 31)).ShouldBeNull();
        TargetReader.Covering(targets, D(9, 1)).ShouldBe(new Volumes(5.5m, null, 11m));
        TargetReader.Covering(targets, D(1, 1, 2031)).ShouldBe(new Volumes(5.5m, null, 11m));
        TargetReader.Covering(targets, D(12, 31, 2025)).ShouldBeNull();
        TargetReader.Covering(Array.Empty<ProductionTarget>(), D(1, 1)).ShouldBeNull();
    }

    [Fact]
    public async Task Targets_need_production_to_see_and_edit_wells_to_change()
    {
        var tenant = await NewTenantAsync("tg-perm");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var id = (await Targets.AddToCompletionAsync(completion.Id, T(D(1, 1)))).Id;

            foreach (var missing in new[] { WellStrapPermissions.Production.Default, WellStrapPermissions.Wells.Default })
            {
                using (Permissions.Deny(missing))
                {
                    await Should.ThrowAsync<AbpAuthorizationException>(() => Targets.GetForWellAsync(well.Id));
                    await Should.ThrowAsync<AbpAuthorizationException>(() => Targets.AddToCompletionAsync(completion.Id, T(D(2, 1))));
                    await Should.ThrowAsync<AbpAuthorizationException>(() => Targets.UpdateAsync(id, T(D(1, 1))));
                    await Should.ThrowAsync<AbpAuthorizationException>(() => Targets.DeleteAsync(id));
                }
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Edit))
            {
                (await Targets.GetForWellAsync(well.Id)).Items.Count.ShouldBe(1);
                await Should.ThrowAsync<AbpAuthorizationException>(() => Targets.AddToCompletionAsync(completion.Id, T(D(2, 1))));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Targets.UpdateAsync(id, T(D(1, 1))));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Targets.DeleteAsync(id));
            }
        });
    }

    [Fact]
    public async Task A_limited_user_has_targets_only_on_their_wells()
    {
        var tenant = await NewTenantAsync("tg-limited");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (near, nearCompletion) = await AddWellAsync(b, "1");
            var (far, farCompletion) = await AddWellAsync(b, "1", On(b, b.Active, place: 2), leaseId: b.Lease2Id);
            await Targets.AddToCompletionAsync(nearCompletion.Id, T(D(1, 1)));
            var theirs = (await Targets.AddToCompletionAsync(farCompletion.Id, T(D(1, 1), oil: 9m))).Id;
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));

            await AsUserAsync(user, async () =>
            {
                (await Targets.GetForWellAsync(near.Id)).Items.Single().Oil.ShouldBe(5.5m);
                async Task NotFoundAsync(Func<Task> call) => (await Should.ThrowAsync<EntityNotFoundException>(call)).Id.ShouldBe(far.Id);
                await NotFoundAsync(() => Targets.GetForWellAsync(far.Id));
                await NotFoundAsync(() => Targets.AddToCompletionAsync(farCompletion.Id, T(D(2, 1))));
                await NotFoundAsync(() => Targets.UpdateAsync(theirs, T(D(1, 1), oil: 1m)));
                await NotFoundAsync(() => Targets.DeleteAsync(theirs));
            });

            (await Targets.GetForWellAsync(far.Id)).Items.Single().Oil.ShouldBe(9m);
        });
    }

    [Fact]
    public async Task Targets_go_with_their_completion_and_their_well()
    {
        var tenant = await NewTenantAsync("tg-delete");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var wells = GetRequiredService<IWellsAppService>();
            var overview = await wells.AddCompletionAsync(well.Id, completion.WellboreId, new SaveCompletionDto
            {
                FirstAssignment = new SaveAssignmentDto { EffectiveDate = new DateOnly(2024, 1, 1), StatusId = b.Active }
            });
            var second = overview.Wellbores.SelectMany(x => x.Completions).Single(x => x.Id != completion.Id).Id;
            await Targets.AddToCompletionAsync(completion.Id, T(D(1, 1)));
            await Targets.AddToCompletionAsync(second, T(D(1, 1), oil: 2m));
            var repository = GetRequiredService<IRepository<ProductionTarget, Guid>>();

            await wells.DeleteCompletionAsync(well.Id, second);
            (await repository.GetListAsync()).Single().CompletionId.ShouldBe(completion.Id);

            await wells.DeleteAsync(well.Id);
            (await repository.GetCountAsync()).ShouldBe(0);
        });
    }

    [Fact]
    public async Task Targets_go_with_their_wellbore()
    {
        var tenant = await NewTenantAsync("tg-wellbore");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var wells = GetRequiredService<IWellsAppService>();
            var sidetrackId = (await wells.AddWellboreAsync(well.Id, new SaveWellboreDto { Name = "ST1" })).Wellbores.Single(x => x.Number == 2).Id;
            var after = await wells.AddCompletionAsync(well.Id, sidetrackId, new SaveCompletionDto
            {
                FirstAssignment = new SaveAssignmentDto { EffectiveDate = new DateOnly(2025, 2, 1), StatusId = b.Active }
            });
            var lateral = after.Wellbores.Single(x => x.Id == sidetrackId).Completions.Single().Id;
            await Targets.AddToCompletionAsync(lateral, T(D(1, 1)));
            await Targets.AddToCompletionAsync(completion.Id, T(D(1, 1), oil: 2m));

            await wells.DeleteWellboreAsync(well.Id, sidetrackId);

            (await GetRequiredService<IRepository<ProductionTarget, Guid>>().GetListAsync()).Single().CompletionId.ShouldBe(completion.Id);
        });
    }
}
