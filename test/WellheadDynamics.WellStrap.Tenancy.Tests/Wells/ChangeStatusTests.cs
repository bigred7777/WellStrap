using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Tenancy.Access;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells;

/// <summary>
/// Changing a well's status without being able to edit the well: the status and the comment change,
/// and nothing else can, whatever is asked.
/// </summary>
public class ChangeStatusTests : AccessTestBase
{
    private IWellsAppService Wells => GetRequiredService<IWellsAppService>();

    private IListsAppService Lists => GetRequiredService<IListsAppService>();

    private sealed record Field(Basics B, Well Well, Completion Completion, Guid PluggedId);

    /// <summary>One well on route A and battery 1, active since 2024. "Plugged" is a status closed to status-only users.</summary>
    private async Task<Field> SeedAsync()
    {
        var b = await SeedBasicsAsync();
        var (well, completion) = await AddWellAsync(b, "1", b.ActiveValues with { Comments = "As drilled." });
        var plugged = await Lists.CreateStatusAsync(new SaveCompletionStatusDto { Code = "PLG", Name = "Plugged", StatusOnlyMaySet = false });
        return new Field(b, well, completion, plugged.Id);
    }

    private static ChangeStatusDto To(Guid statusId, int daysAgo = 0, string? comments = null) =>
        new() { EffectiveDate = Today.AddDays(-daysAgo), StatusId = statusId, Comments = comments };

    private async Task<CompletionAssignment> LatestAsync(Guid completionId) =>
        (await CompletionAsync(completionId)).Assignments.OrderByDescending(x => x.EffectiveDate).First();

    private static IDisposable StatusOnly(TestPermissions permissions) =>
        permissions.Deny(WellStrapPermissions.Wells.Edit, WellStrapPermissions.Wells.Delete, WellStrapPermissions.Setup);

    [Fact]
    public async Task Only_the_status_and_the_comment_change()
    {
        var tenant = await NewTenantAsync("status-only");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var before = (await LatestAsync(f.Completion.Id)).ToValues();

            using (StatusOnly(Permissions))
            {
                var answer = await Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(f.B.ShutIn, 2, "Waiting on a pulling unit."));
                answer.Id.ShouldBe(f.Well.Id);
            }

            var row = await LatestAsync(f.Completion.Id);
            row.EffectiveDate.ShouldBe(Today.AddDays(-2));
            row.ToValues().ShouldBe(before with { StatusId = f.B.ShutIn, Comments = "Waiting on a pulling unit." });
            (await CompletionAsync(f.Completion.Id)).Assignments.Count.ShouldBe(2);
        });
    }

    [Fact]
    public async Task The_values_carried_are_those_in_force_on_the_date()
    {
        var tenant = await NewTenantAsync("status-carried");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var b = f.B;
            // Ten days ago the well moved to battery 2 and route B; three days ago to foreman 2.
            var moved = new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.ForemanId, RouteId: b.Route2Id);
            await ChangeAsync(await CompletionAsync(f.Completion.Id), 10, moved);
            await ChangeAsync(await CompletionAsync(f.Completion.Id), 3, moved with { ForemanId = b.Foreman2Id });

            using (StatusOnly(Permissions))
            {
                // Dated between the two: it carries the row of ten days ago, not the latest.
                await Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(b.ShutIn, 5));
                // Dated today: it carries the latest.
                await Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(b.ShutIn, 0));
            }

            var rows = (await CompletionAsync(f.Completion.Id)).Assignments.ToDictionary(x => x.EffectiveDate, x => x.ToValues());
            rows[Today.AddDays(-5)].ShouldBe(moved with { StatusId = b.ShutIn });
            rows[Today].ShouldBe(moved with { StatusId = b.ShutIn, ForemanId = b.Foreman2Id });
            // The rows that were there are as they were.
            rows[Today.AddDays(-3)].ShouldBe(moved with { ForemanId = b.Foreman2Id });
        });
    }

    [Fact]
    public async Task It_takes_the_status_permission_or_edit_wells()
    {
        var tenant = await NewTenantAsync("status-perm");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            using (Permissions.Deny(WellStrapPermissions.Wells.Edit, WellStrapPermissions.Wells.Status))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(f.B.ShutIn)));
            }

            // Field entry is not enough either.
            (await LatestAsync(f.Completion.Id)).StatusId.ShouldBe(f.B.Active);

            using (Permissions.Deny(WellStrapPermissions.Wells.Status))
            {
                await Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(f.B.ShutIn, 1));
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Edit))
            {
                await Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(f.B.Active, 0));
            }

            (await LatestAsync(f.Completion.Id)).StatusId.ShouldBe(f.B.Active);
        });
    }

    [Fact]
    public async Task A_status_closed_to_status_only_users_takes_edit_wells_to_set_but_not_to_leave()
    {
        var tenant = await NewTenantAsync("status-closed");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            using (StatusOnly(Permissions))
            {
                var refused = await Should.ThrowAsync<BusinessException>(
                    () => Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(f.PluggedId, 1)));
                refused.Code.ShouldBe("WellStrap:Wells:StatusNotAllowed");
                refused.Data["Status"].ShouldBe("Plugged");
            }

            (await CompletionAsync(f.Completion.Id)).Assignments.Count.ShouldBe(1);

            // Someone who may edit wells can set it, this way too.
            await Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(f.PluggedId, 1));
            (await LatestAsync(f.Completion.Id)).StatusId.ShouldBe(f.PluggedId);

            // And a status-only user can bring the well out of it.
            using (StatusOnly(Permissions))
            {
                await Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(f.B.Active, 0));
            }

            (await LatestAsync(f.Completion.Id)).StatusId.ShouldBe(f.B.Active);
        });
    }

    [Fact]
    public async Task The_rules_of_a_full_change_hold()
    {
        var tenant = await NewTenantAsync("status-rules");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            async Task<string?> RefusalAsync(ChangeStatusDto input) =>
                (await Should.ThrowAsync<BusinessException>(() => Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, input))).Code;

            // The same answers the full change gives.
            (await RefusalAsync(To(f.B.ShutIn, -1))).ShouldBe("WellStrap:Completions:FutureEffectiveDate");
            await Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(f.B.ShutIn, 4));
            (await RefusalAsync(To(f.B.Active, 4))).ShouldBe("WellStrap:Completions:DuplicateEffectiveDate");

            // A status that is no longer in use is refused for everyone.
            var old = await Lists.CreateStatusAsync(new SaveCompletionStatusDto { Code = "OLD", Name = "Old", IsActive = false });
            var full = await Should.ThrowAsync<BusinessException>(() => Wells.RecordChangeAsync(
                f.Well.Id, f.Completion.Id, new SaveAssignmentDto { EffectiveDate = Today, StatusId = old.Id }));
            (await RefusalAsync(To(old.Id))).ShouldBe(full.Code);

            // Before the completion's first record there is nothing to carry.
            (await RefusalAsync(new ChangeStatusDto { EffectiveDate = new DateOnly(2023, 6, 1), StatusId = f.B.ShutIn }))
                .ShouldBe("WellStrap:Wells:StatusBeforeFirstRecord");

            // A status that does not exist, and a completion of another well.
            await Should.ThrowAsync<Exception>(() => Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(Guid.NewGuid())));
            var (other, _) = await AddWellAsync(f.B, "2");
            await Should.ThrowAsync<EntityNotFoundException>(() => Wells.ChangeStatusAsync(other.Id, f.Completion.Id, To(f.B.ShutIn)));
        });
    }

    [Fact]
    public async Task A_well_outside_the_callers_access_is_not_found()
    {
        var tenant = await NewTenantAsync("status-access");
        await InTenantAsync(tenant, async () =>
        {
            var f = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, f.B.Route2Id));
            await AsUserAsync(user, () => Should.ThrowAsync<EntityNotFoundException>(
                () => Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(f.B.ShutIn))));

            await LimitAsync(user, (AccessKind.Route, f.B.RouteId));
            await AsUserAsync(user, () => Wells.ChangeStatusAsync(f.Well.Id, f.Completion.Id, To(f.B.ShutIn)));
            // A status change cannot take the well out of anyone's access.
            (await AsUserAsync(user, () => Scope.CanSeeWellAsync(f.Well.Id))).ShouldBeTrue();
        });
    }
}
