using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells;

public class WellsAppServiceTests : WellsTestBase
{
    private IWellsAppService Wells => GetRequiredService<IWellsAppService>();
    private IListsAppService Lists => GetRequiredService<IListsAppService>();
    private IRepository<Well, Guid> WellRepository => GetRequiredService<IRepository<Well, Guid>>();
    private IRepository<Wellbore, Guid> WellboreRepository => GetRequiredService<IRepository<Wellbore, Guid>>();
    private IRepository<Completion, Guid> CompletionRepository => GetRequiredService<IRepository<Completion, Guid>>();

    private static CreateWellDto NewWell(Basics b, string number, string? api = null) => new()
    {
        LeaseId = b.LeaseId,
        WellNumber = number,
        ApiNumber = api,
        State = "nm",
        County = "Eddy",
        WellGroupId = b.GroupId,
        Wellbore = new SaveWellboreDto { Latitude = 32.5m, Longitude = -104.2m, TotalDepth = 9000, PlugBackDepth = 8900 },
        Completion = new CompletionFieldsDto { Name = "Lower", FieldId = b.FieldId, WorkingInterest = 1m },
        Assignment = new SaveAssignmentDto
        {
            EffectiveDate = new DateOnly(2024, 1, 1),
            StatusId = b.Active,
            ClassId = b.Oil,
            LiftTypeId = b.Rod,
            BatteryId = b.BatteryId,
            ForemanId = b.ForemanId,
            RouteId = b.RouteId
        }
    };

    [Fact]
    public async Task Create_makes_well_wellbore_completion_and_first_assignment_together()
    {
        var tenant = await NewTenantAsync("was-create");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var created = await Wells.CreateAsync(NewWell(b, "1", "30-015-91234"));

            created.ApiNumber.ShouldBe("3001591234");
            created.State.ShouldBe("NM");
            created.Lease.Name.ShouldBe("Arroyo State");
            created.Operator.Name.ShouldBe("Juniper Basin Oil");
            created.WellGroup!.Name.ShouldBe("Core");
            var bore = created.Wellbores.Single();
            bore.Number.ShouldBe(1);
            bore.TotalDepth.ShouldBe(9000);
            var completion = bore.Completions.Single();
            completion.Name.ShouldBe("Lower");
            completion.Field!.Name.ShouldBe("Juniper Draw");
            completion.Current.Status.Code.ShouldBe("A");
            completion.Current.Battery!.Name.ShouldBe("Arroyo Central");
            completion.History.Count.ShouldBe(1);
        });
    }

    [Fact]
    public async Task Failed_create_leaves_nothing_behind()
    {
        var tenant = await NewTenantAsync("was-failed");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var input = NewWell(b, "1");
            input.Assignment.StatusId = Guid.NewGuid();
            await Should.ThrowAsync<BusinessException>(() => Wells.CreateAsync(input));

            var badInterest = NewWell(b, "2");
            badInterest.Completion.WorkingInterest = 3m;
            await Should.ThrowAsync<BusinessException>(() => Wells.CreateAsync(badInterest));
        });
        await InTenantAsync(tenant, async () =>
        {
            (await WellRepository.GetCountAsync()).ShouldBe(0);
            (await CompletionRepository.GetCountAsync()).ShouldBe(0);
        });
    }

    [Fact]
    public async Task Overview_lists_history_newest_first_and_names_every_reference()
    {
        var tenant = await NewTenantAsync("was-history");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = await Wells.CreateAsync(NewWell(b, "1"));
            var completionId = well.Wellbores[0].Completions[0].Id;

            await Wells.RecordChangeAsync(well.Id, completionId, new SaveAssignmentDto
            {
                EffectiveDate = new DateOnly(2025, 6, 1), StatusId = b.ShutIn, ClassId = b.Oil, RouteId = b.Route2Id
            });
            var after = await Wells.RecordChangeAsync(well.Id, completionId, new SaveAssignmentDto
            {
                EffectiveDate = new DateOnly(2024, 9, 1), StatusId = b.Active, ClassId = b.Injection, ForemanId = b.Foreman2Id
            });

            var completion = after.Wellbores[0].Completions[0];
            completion.History.Select(x => x.EffectiveDate).ShouldBe(new[]
            {
                new DateOnly(2025, 6, 1), new DateOnly(2024, 9, 1), new DateOnly(2024, 1, 1)
            });
            completion.Current.Status.Name.ShouldBe("Shut-in");
            completion.Current.Route!.Name.ShouldBe("Route B");
            completion.History[1].Class!.Name.ShouldBe("Water injection");
            completion.History[1].Foreman!.Name.ShouldBe("Lee Tran");
            completion.History[2].LiftType!.Name.ShouldBe("Rod pump");
        });
    }

    [Fact]
    public async Task Renaming_a_foreman_changes_the_name_on_the_overview()
    {
        var tenant = await NewTenantAsync("was-rename");
        Guid wellId = default;
        Basics b = null!;
        await InTenantAsync(tenant, async () =>
        {
            b = await SeedBasicsAsync();
            wellId = (await Wells.CreateAsync(NewWell(b, "1"))).Id;
        });
        await InTenantAsync(tenant, () =>
            Lists.UpdateItemAsync(b.ForemanId, new SaveListItemDto { Kind = ListKind.Foreman, Name = "Dana Ortiz-Vega" }));
        await InTenantAsync(tenant, async () =>
            (await Wells.GetAsync(wellId)).Wellbores[0].Completions[0].Current.Foreman!.Name.ShouldBe("Dana Ortiz-Vega"));
    }

    [Fact]
    public async Task Inactive_foreman_still_shows_on_the_well_that_uses_it()
    {
        var tenant = await NewTenantAsync("was-inactive");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = await Wells.CreateAsync(NewWell(b, "1"));
            await Lists.UpdateItemAsync(b.ForemanId, new SaveListItemDto { Kind = ListKind.Foreman, Name = "Dana Ortiz", IsActive = false });

            var foreman = (await Wells.GetAsync(well.Id)).Wellbores[0].Completions[0].Current.Foreman!;
            foreman.Name.ShouldBe("Dana Ortiz");
            foreman.IsActive.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Deleting_a_well_removes_its_wellbores_completions_and_assignments()
    {
        var tenant = await NewTenantAsync("was-delete");
        Guid wellId = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = await Wells.CreateAsync(NewWell(b, "1"));
            wellId = well.Id;
            await Wells.AddWellboreAsync(wellId, new SaveWellboreDto { Name = "ST1" });
            await Wells.CreateAsync(NewWell(b, "2"));
        });
        await InTenantAsync(tenant, () => Wells.DeleteAsync(wellId));
        await InTenantAsync(tenant, async () =>
        {
            await Should.ThrowAsync<EntityNotFoundException>(() => Wells.GetAsync(wellId));
            (await WellRepository.GetCountAsync()).ShouldBe(1);
            (await WellboreRepository.GetCountAsync()).ShouldBe(1);
            (await CompletionRepository.GetCountAsync()).ShouldBe(1);
        });
    }

    [Fact]
    public async Task Deleted_wells_api_number_and_well_number_can_be_used_by_a_new_well()
    {
        var tenant = await NewTenantAsync("was-reuse");
        Guid wellId = default;
        Basics b = null!;
        await InTenantAsync(tenant, async () =>
        {
            b = await SeedBasicsAsync();
            wellId = (await Wells.CreateAsync(NewWell(b, "1", "3001591234"))).Id;
        });
        await InTenantAsync(tenant, () => Wells.DeleteAsync(wellId));
        await InTenantAsync(tenant, async () =>
        {
            var again = await Wells.CreateAsync(NewWell(b, "1", "30-015-91234-00"));
            again.Id.ShouldNotBe(wellId);
        });
    }

    [Fact]
    public async Task Sidetrack_and_second_completion_appear_under_the_right_wellbore()
    {
        var tenant = await NewTenantAsync("was-sidetrack");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = await Wells.CreateAsync(NewWell(b, "2H"));
            var withSidetrack = await Wells.AddWellboreAsync(well.Id, new SaveWellboreDto { Name = "ST1", IsHorizontal = true });
            var sidetrackId = withSidetrack.Wellbores.Single(x => x.Number == 2).Id;

            var after = await Wells.AddCompletionAsync(well.Id, sidetrackId, new SaveCompletionDto
            {
                Name = "Lateral",
                FirstAssignment = new SaveAssignmentDto { EffectiveDate = new DateOnly(2025, 2, 1), StatusId = b.Active }
            });

            after.Wellbores.Select(x => x.Number).ShouldBe(new[] { 1, 2 });
            after.Wellbores[0].Completions.Single().Name.ShouldBe("Lower");
            after.Wellbores[1].Completions.Single().Name.ShouldBe("Lateral");
            after.Wellbores[1].IsHorizontal.ShouldBeTrue();

            (await Should.ThrowAsync<BusinessException>(() =>
                    Wells.UpdateWellboreAsync(well.Id, sidetrackId, new SaveWellboreDto { TotalDepth = 100, PlugBackDepth = 200 })))
                .Code.ShouldBe("WellStrap:Wells:PlugBackBelowTotalDepth");
        });
    }

    [Fact]
    public async Task Saving_a_wellbore_sets_and_clears_its_parent()
    {
        var tenant = await NewTenantAsync("was-parent");
        Guid wellId = default, otherBore = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = await Wells.CreateAsync(NewWell(b, "2H"));
            var other = await Wells.CreateAsync(NewWell(b, "3"));
            wellId = well.Id;
            otherBore = other.Wellbores[0].Id;
            var first = well.Wellbores[0].Id;

            var added = await Wells.AddWellboreAsync(well.Id, new SaveWellboreDto { Name = "ST1", ParentWellboreId = first, KickOffPoint = 5200 });
            var sidetrack = added.Wellbores[1];
            sidetrack.ParentWellboreId.ShouldBe(first);
            sidetrack.KickOffPoint.ShouldBe(5200);

            (await Should.ThrowAsync<BusinessException>(() => Wells.DeleteWellboreAsync(well.Id, first)))
                .Code.ShouldBe("WellStrap:Wellbores:HasSidetracks");
            (await Should.ThrowAsync<BusinessException>(() =>
                    Wells.UpdateWellboreAsync(well.Id, first, new SaveWellboreDto { ParentWellboreId = sidetrack.Id })))
                .Code.ShouldBe("WellStrap:Wellbores:ParentLoop");
            (await Should.ThrowAsync<BusinessException>(() =>
                    Wells.UpdateWellboreAsync(well.Id, sidetrack.Id, new SaveWellboreDto { ParentWellboreId = otherBore })))
                .Code.ShouldBe("WellStrap:Wellbores:ParentNotInThisWell");
        });

        await InTenantAsync(tenant, async () =>
        {
            // The refusals left what was saved alone.
            var well = await Wells.GetAsync(wellId);
            well.Wellbores[1].ParentWellboreId.ShouldBe(well.Wellbores[0].Id);

            var cleared = await Wells.UpdateWellboreAsync(wellId, well.Wellbores[1].Id, new SaveWellboreDto { Name = "ST1" });
            cleared.Wellbores[1].ParentWellboreId.ShouldBeNull();
            (await Wells.DeleteWellboreAsync(wellId, well.Wellbores[0].Id)).Wellbores.Single().Name.ShouldBe("ST1");
        });
    }

    [Fact]
    public async Task A_well_with_a_sidetrack_that_names_its_parent_can_be_deleted()
    {
        var tenant = await NewTenantAsync("was-delparent");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = await Wells.CreateAsync(NewWell(b, "2H"));
            await Wells.AddWellboreAsync(well.Id, new SaveWellboreDto { Name = "ST1", ParentWellboreId = well.Wellbores[0].Id });

            await Wells.DeleteAsync(well.Id);

            (await Wells.GetListAsync(new WellListInput())).TotalCount.ShouldBe(0);
        });
    }

    [Fact]
    public async Task Deleting_a_sidetrack_removes_it_and_its_completions_but_the_last_wellbore_stays()
    {
        var tenant = await NewTenantAsync("was-delbore");
        Guid wellId = default, sidetrackId = default, originalId = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = await Wells.CreateAsync(NewWell(b, "2H"));
            wellId = well.Id;
            originalId = well.Wellbores[0].Id;
            sidetrackId = (await Wells.AddWellboreAsync(wellId, new SaveWellboreDto { Name = "ST1" })).Wellbores[1].Id;
            await Wells.AddCompletionAsync(wellId, sidetrackId, new SaveCompletionDto
            {
                FirstAssignment = new SaveAssignmentDto { EffectiveDate = new DateOnly(2025, 2, 1), StatusId = b.Active }
            });
        });
        await InTenantAsync(tenant, async () =>
        {
            var after = await Wells.DeleteWellboreAsync(wellId, sidetrackId);
            after.Wellbores.Select(x => x.Number).ShouldBe(new[] { 1 });
        });
        await InTenantAsync(tenant, async () =>
        {
            (await Wells.GetAsync(wellId)).Wellbores.Single().Completions.Count.ShouldBe(1);
            (await CompletionRepository.GetCountAsync()).ShouldBe(1);
            (await Should.ThrowAsync<BusinessException>(() => Wells.DeleteWellboreAsync(wellId, originalId)))
                .Code.ShouldBe("WellStrap:Wells:LastWellbore");
        });
    }

    [Fact]
    public async Task Correcting_and_deleting_history_entries()
    {
        var tenant = await NewTenantAsync("was-correct");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = await Wells.CreateAsync(NewWell(b, "1"));
            var completion = well.Wellbores[0].Completions[0];

            var corrected = await Wells.CorrectAssignmentAsync(well.Id, completion.Id, completion.Current.Id, new SaveAssignmentDto
            {
                EffectiveDate = new DateOnly(2023, 12, 15), StatusId = b.Active, ClassId = b.Oil
            });
            corrected.Wellbores[0].Completions[0].Current.EffectiveDate.ShouldBe(new DateOnly(2023, 12, 15));
            corrected.Wellbores[0].Completions[0].Current.Battery.ShouldBeNull();

            (await Should.ThrowAsync<BusinessException>(() =>
                    Wells.DeleteAssignmentAsync(well.Id, completion.Id, completion.Current.Id)))
                .Code.ShouldBe("WellStrap:Completions:LastAssignment");

            (await Should.ThrowAsync<BusinessException>(() => Wells.RecordChangeAsync(well.Id, completion.Id,
                    new SaveAssignmentDto { EffectiveDate = DateOnly.FromDateTime(DateTime.Now.AddDays(2)), StatusId = b.Active })))
                .Code.ShouldBe("WellStrap:Completions:FutureEffectiveDate");
        });
    }

    [Fact]
    public async Task Edit_without_the_edit_permission_is_refused()
    {
        var tenant = await NewTenantAsync("was-noedit");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = await Wells.CreateAsync(NewWell(b, "1"));
            using (Permissions.Deny(WellStrapPermissions.Wells.Edit))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Wells.CreateAsync(NewWell(b, "2")));
                await Should.ThrowAsync<AbpAuthorizationException>(() =>
                    Wells.AddWellboreAsync(well.Id, new SaveWellboreDto()));
                (await Wells.GetAsync(well.Id)).WellNumber.ShouldBe("1");
            }
        });
    }

    [Fact]
    public async Task Delete_needs_the_delete_permission_not_just_edit()
    {
        var tenant = await NewTenantAsync("was-nodelete");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var well = await Wells.CreateAsync(NewWell(b, "1"));
            using (Permissions.Deny(WellStrapPermissions.Wells.Delete))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Wells.DeleteAsync(well.Id));
            }

            await Wells.DeleteAsync(well.Id);
        });
    }
}
