using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Access;

/// <summary>The wells list, a well's pages and every change to a well, for a user limited to one route.</summary>
public class WellsAccessTests : AccessTestBase
{
    private IWellsAppService Wells => GetRequiredService<IWellsAppService>();
    private IWellDetailAppService Detail => GetRequiredService<IWellDetailAppService>();

    private sealed record Field(Basics B, Guid User, Well Mine, Completion MineC, Well Also, Well Theirs, Completion TheirsC);

    /// <summary>Wells 1 and 2 are on route A; well 3 is on route B with the other foreman, on the other lease. The user has route A.</summary>
    private async Task<Field> SeedAsync()
    {
        var b = await SeedBasicsAsync();
        var (mine, mineC) = await AddWellAsync(b, "1");
        var (also, _) = await AddWellAsync(b, "2");
        var (theirs, theirsC) = await AddWellAsync(b, "3", OtherRoute(b), leaseId: b.Lease2Id);
        var user = Guid.NewGuid();
        await LimitAsync(user, (AccessKind.Route, b.RouteId));
        return new Field(b, user, mine, mineC, also, theirs, theirsC);
    }

    private static AssignmentValues OtherRoute(Basics b) =>
        new(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id);

    private static SaveAssignmentDto Change(Basics b, Guid? routeId, int daysAgo = 1, bool confirm = false) => new()
    {
        EffectiveDate = Day(daysAgo), StatusId = b.Active, ClassId = b.Oil, LiftTypeId = b.Rod, BatteryId = b.BatteryId,
        ForemanId = b.ForemanId, RouteId = routeId, ConfirmLeavesAccess = confirm
    };

    private static CreateWellDto NewWell(Basics b, string number, Guid routeId) => new()
    {
        LeaseId = b.LeaseId, WellNumber = number, State = "NM",
        Assignment = new SaveAssignmentDto { EffectiveDate = new DateOnly(2024, 1, 1), StatusId = b.Active, ClassId = b.Oil, BatteryId = b.BatteryId, RouteId = routeId }
    };

    private static UpdateWellDto Edit(Well well, Guid leaseId, bool confirm = false) =>
        new() { LeaseId = leaseId, WellNumber = well.WellNumber, State = well.State, ConfirmLeavesAccess = confirm };

    [Fact]
    public async Task The_list_has_only_their_wells_and_counts_only_those()
    {
        var tenant = await NewTenantAsync("wa-list");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var all = await Wells.GetListAsync(new WellListInput());
            all.TotalCount.ShouldBe(3);

            await AsUserAsync(f.User, async () =>
            {
                var list = await Wells.GetListAsync(new WellListInput());
                list.TotalCount.ShouldBe(2);
                list.Items.Select(x => x.Id).OrderBy(x => x).ShouldBe(new[] { f.Mine.Id, f.Also.Id }.OrderBy(x => x));

                // Filters narrow inside what they see, and cannot reach outside it.
                (await Wells.GetListAsync(new WellListInput { Filter = "1" })).Items.Select(x => x.Id).ShouldBe(new[] { f.Mine.Id });
                (await Wells.GetListAsync(new WellListInput { RouteId = f.B.Route2Id })).TotalCount.ShouldBe(0);
                (await Wells.GetListAsync(new WellListInput { LeaseId = f.B.Lease2Id })).TotalCount.ShouldBe(0);
                (await Wells.GetListAsync(new WellListInput { MaxResultCount = 1 })).TotalCount.ShouldBe(2);
            });

            var nobody = Guid.NewGuid();
            await LimitAsync(nobody);
            (await AsUserAsync(nobody, () => Wells.GetListAsync(new WellListInput()))).TotalCount.ShouldBe(0);
        });
    }

    [Fact]
    public async Task A_well_outside_is_not_found_for_reading_or_changing()
    {
        var tenant = await NewTenantAsync("wa-out");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var theirs = f.Theirs.Id;
            var theirBore = f.Theirs.Wellbores.First().Id;
            var bore = new SaveWellboreDto { TotalDepth = 5000 };
            await AsUserAsync(f.User, async () =>
            {
                async Task NotFound(Func<Task> call) => await Should.ThrowAsync<EntityNotFoundException>(call);
                async Task Refused(Func<Task> call)
                {
                    var refusal = await Should.ThrowAsync<Exception>(call);
                    (refusal is EntityNotFoundException || refusal is BusinessException).ShouldBeTrue(refusal.ToString());
                }
                await NotFound(() => Wells.GetAsync(theirs));
                await NotFound(() => Wells.UpdateAsync(theirs, Edit(f.Theirs, f.B.Lease2Id)));
                await NotFound(() => Wells.DeleteAsync(theirs));
                await NotFound(() => Wells.AddWellboreAsync(theirs, bore));
                await NotFound(() => Wells.UpdateWellboreAsync(theirs, theirBore, bore));
                await NotFound(() => Wells.DeleteWellboreAsync(theirs, theirBore));
                await NotFound(() => Wells.AddCompletionAsync(theirs, theirBore, new SaveCompletionDto { FirstAssignment = Change(f.B, f.B.RouteId) }));
                await NotFound(() => Wells.UpdateCompletionAsync(theirs, f.TheirsC.Id, new SaveCompletionDto()));
                await NotFound(() => Wells.DeleteCompletionAsync(theirs, f.TheirsC.Id));
                await NotFound(() => Wells.RecordChangeAsync(theirs, f.TheirsC.Id, Change(f.B, f.B.RouteId)));
                await NotFound(() => Wells.CorrectAssignmentAsync(theirs, f.TheirsC.Id, f.TheirsC.Assignments.First().Id, Change(f.B, f.B.RouteId)));
                await NotFound(() => Wells.DeleteAssignmentAsync(theirs, f.TheirsC.Id, f.TheirsC.Assignments.First().Id));
                await NotFound(() => Detail.GetAsync(theirs));
                await NotFound(() => Detail.RunStringAsync(theirs, new RunStringDto { WellboreId = theirBore, RunDate = Day(10) }));
                await NotFound(() => Detail.AddPerforationAsync(theirs, new SavePerforationDto { CompletionId = f.TheirsC.Id, Top = 100, Bottom = 110 }));
                await NotFound(() => Detail.AddHoleSectionAsync(theirs, new SaveHoleSectionDto()));

                // A child of the outside well passed with a well they can see is refused too: not found, or not part of that well.
                await Refused(() => Wells.UpdateCompletionAsync(f.Mine.Id, f.TheirsC.Id, new SaveCompletionDto()));
                await Refused(() => Wells.RecordChangeAsync(f.Mine.Id, f.TheirsC.Id, Change(f.B, f.B.RouteId)));
                await Refused(() => Wells.DeleteCompletionAsync(f.Mine.Id, f.TheirsC.Id));
                await Refused(() => Wells.UpdateWellboreAsync(f.Mine.Id, theirBore, bore));
                await Refused(() => Detail.AddPerforationAsync(f.Mine.Id, new SavePerforationDto { CompletionId = f.TheirsC.Id, Top = 100, Bottom = 110 }));

                // Their own well opens and changes as before.
                (await Wells.GetAsync(f.Mine.Id)).Id.ShouldBe(f.Mine.Id);
                (await Detail.GetAsync(f.Mine.Id)).ShouldNotBeNull();
                await Wells.AddWellboreAsync(f.Mine.Id, bore);
                await Wells.UpdateAsync(f.Mine.Id, Edit(f.Mine, f.B.LeaseId));
            });

            // Nothing outside was touched, and someone unlimited still opens everything.
            (await Wells.GetAsync(theirs)).Wellbores.Count.ShouldBe(1);
            (await Detail.GetAsync(theirs)).ShouldNotBeNull();
        });
    }

    [Fact]
    public async Task A_well_can_only_be_created_inside_ones_own_access()
    {
        var tenant = await NewTenantAsync("wa-create");
        var f = default(Field)!;
        await InTenantAsync(tenant, async () => f = await SeedAsync());

        (await Should.ThrowAsync<BusinessException>(() => AsARequestAsync(tenant, () => AsUserAsync(f.User, () =>
            Wells.CreateAsync(NewWell(f.B, "50", f.B.Route2Id)))))).Code.ShouldBe("WellStrap:Access:OutsideYourAccess");
        await InTenantAsync(tenant, async () =>
        {
            (await Wells.GetListAsync(new WellListInput())).TotalCount.ShouldBe(3);
            var made = await AsUserAsync(f.User, () => Wells.CreateAsync(NewWell(f.B, "51", f.B.RouteId)));
            (await AsUserAsync(f.User, () => Wells.GetAsync(made.Id))).WellNumber.ShouldBe("51");
            // Someone unlimited creates wherever they like.
            await Wells.CreateAsync(NewWell(f.B, "52", f.B.Route2Id));
        });
    }

    [Fact]
    public async Task A_change_that_takes_a_well_out_needs_saying_so()
    {
        var tenant = await NewTenantAsync("wa-leave");
        var f = default(Field)!;
        await InTenantAsync(tenant, async () => f = await SeedAsync());

        // Refused the first time, and nothing is saved.
        (await Should.ThrowAsync<BusinessException>(() => AsARequestAsync(tenant, () => AsUserAsync(f.User, () =>
            Wells.RecordChangeAsync(f.Mine.Id, f.MineC.Id, Change(f.B, f.B.Route2Id)))))).Code.ShouldBe("WellStrap:Access:WouldLeaveYourAccess");
        await InTenantAsync(tenant, async () =>
        {
            (await CompletionAsync(f.MineC.Id)).Assignments.Count.ShouldBe(1);
            await AsUserAsync(f.User, async () =>
            {
                // A change that keeps the well in is saved without the question.
                await Wells.RecordChangeAsync(f.Mine.Id, f.MineC.Id, Change(f.B, f.B.RouteId, 3));
                // Confirmed, the move is saved and the well is gone for them.
                await Wells.RecordChangeAsync(f.Mine.Id, f.MineC.Id, Change(f.B, f.B.Route2Id, 1, confirm: true));
                await Should.ThrowAsync<EntityNotFoundException>(() => Wells.GetAsync(f.Mine.Id));
                (await Wells.GetListAsync(new WellListInput())).Items.Select(x => x.Id).ShouldBe(new[] { f.Also.Id });
            });
            (await CompletionAsync(f.MineC.Id)).Assignments.Count.ShouldBe(3);

            // Moved onto their route by someone else, a well appears.
            await Wells.RecordChangeAsync(f.Theirs.Id, f.TheirsC.Id, Change(f.B, f.B.RouteId));
            (await AsUserAsync(f.User, () => Wells.GetAsync(f.Theirs.Id))).Id.ShouldBe(f.Theirs.Id);
        });
    }

    [Fact]
    public async Task Correcting_or_deleting_history_and_deleting_a_completion_can_take_a_well_out_too()
    {
        var tenant = await NewTenantAsync("wa-leave2");
        var f = default(Field)!;
        var second = default(Completion)!;
        await InTenantAsync(tenant, async () =>
        {
            f = await SeedAsync();
            // Well 1 was on route B until five days ago; well 2 has a second completion on route B.
            await GetRequiredService<CompletionManager>().CorrectAsync(f.MineC, f.MineC.Assignments.First().Id, new DateOnly(2024, 1, 1), OtherRoute(f.B));
            await GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<Completion, Guid>>().UpdateAsync(f.MineC, autoSave: true);
            await ChangeAsync(f.MineC, 5, f.B.ActiveValues);
            var alsoC = (await GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<Completion, Guid>>().GetListAsync(x => x.WellId == f.Also.Id)).Single();
            await ChangeAsync(alsoC, 4, OtherRoute(f.B));
            second = await GetRequiredService<CompletionManager>().CreateAsync(f.Also, f.Also.Wellbores.First().Id, null, Day(30), f.B.ActiveValues);
            await GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<Completion, Guid>>().InsertAsync(second, autoSave: true);
        });

        var latest = Guid.Empty;
        await InTenantAsync(tenant, async () => latest = (await CompletionAsync(f.MineC.Id)).Assignments.OrderBy(x => x.EffectiveDate).Last().Id);

        async Task Refused(Func<Task> call) =>
            (await Should.ThrowAsync<BusinessException>(() => AsARequestAsync(tenant, () => AsUserAsync(f.User, call)))).Code
            .ShouldBe("WellStrap:Access:WouldLeaveYourAccess");

        await Refused(() => Wells.CorrectAssignmentAsync(f.Mine.Id, f.MineC.Id, latest, Change(f.B, f.B.Route2Id, 5)));
        await Refused(() => Wells.DeleteAssignmentAsync(f.Mine.Id, f.MineC.Id, latest));
        await Refused(() => Wells.DeleteCompletionAsync(f.Also.Id, second.Id));

        await InTenantAsync(tenant, async () =>
        {
            (await CompletionAsync(f.MineC.Id)).Assignments.Count.ShouldBe(2);
            (await CompletionAsync(second.Id)).ShouldNotBeNull();
            await AsUserAsync(f.User, async () =>
            {
                await Wells.DeleteAssignmentAsync(f.Mine.Id, f.MineC.Id, latest, confirmLeavesAccess: true);
                await Should.ThrowAsync<EntityNotFoundException>(() => Wells.GetAsync(f.Mine.Id));
                await Wells.DeleteCompletionAsync(f.Also.Id, second.Id, confirmLeavesAccess: true);
                await Should.ThrowAsync<EntityNotFoundException>(() => Wells.GetAsync(f.Also.Id));
            });
        });
    }

    [Fact]
    public async Task Moving_a_well_to_another_lease_can_take_it_out_for_someone_limited_by_lease()
    {
        var tenant = await NewTenantAsync("wa-lease");
        var f = default(Field)!;
        var user = Guid.NewGuid();
        await InTenantAsync(tenant, async () =>
        {
            f = await SeedAsync();
            await LimitAsync(user, (AccessKind.Lease, f.B.LeaseId));
        });

        (await Should.ThrowAsync<BusinessException>(() => AsARequestAsync(tenant, () => AsUserAsync(user, () =>
            Wells.UpdateAsync(f.Mine.Id, Edit(f.Mine, f.B.Lease2Id)))))).Code.ShouldBe("WellStrap:Access:WouldLeaveYourAccess");
        await InTenantAsync(tenant, async () =>
        {
            (await Wells.GetAsync(f.Mine.Id)).LeaseId.ShouldBe(f.B.LeaseId);
            await AsUserAsync(user, async () =>
            {
                await Wells.UpdateAsync(f.Mine.Id, Edit(f.Mine, f.B.Lease2Id, confirm: true));
                await Should.ThrowAsync<EntityNotFoundException>(() => Wells.GetAsync(f.Mine.Id));
            });
            (await Wells.GetAsync(f.Mine.Id)).LeaseId.ShouldBe(f.B.Lease2Id);
        });
    }
}
