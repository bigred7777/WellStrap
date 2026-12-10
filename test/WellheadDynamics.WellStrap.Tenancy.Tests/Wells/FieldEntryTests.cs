using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Tenancy.Access;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells;

/// <summary>
/// What "Enter field readings on wells" allows on its own: fluid levels and a wellbore's location and
/// directions, and nothing else on a well.
/// </summary>
public class FieldEntryTests : AccessTestBase
{
    private const string Field = WellStrapPermissions.Wells.FieldEntry;
    private const string Edit = WellStrapPermissions.Wells.Edit;
    private const string Delete = WellStrapPermissions.Wells.Delete;

    private IWellsAppService Wells => GetRequiredService<IWellsAppService>();
    private IWellDetailAppService Detail => GetRequiredService<IWellDetailAppService>();

    private static SaveFluidLevelDto Level(Guid completionId, int daysAgo, decimal depth) =>
        new() { CompletionId = completionId, Date = Day(daysAgo), Depth = depth };

    private static SaveWellboreLocationDto Location(string? where = "4 mi NE of Loco Hills", string? how = "Lease road north 1.2 mi, second cattle guard, east.") =>
        new() { GeneralLocation = where, DrivingDirections = how };

    private static int Levels(WellDetailDto detail) => detail.Wellbores.Sum(b => b.Completions.Sum(c => c.FluidLevels.Count));

    private static Task Refused(Func<Task> call) => Should.ThrowAsync<AbpAuthorizationException>(call);

    [Fact]
    public async Task With_field_entry_and_no_edit_fluid_levels_are_added_changed_and_deleted()
    {
        var tenant = await NewTenantAsync("fe-levels");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");

            using (Permissions.Deny(Edit, Delete))
            {
                var added = await Detail.AddFluidLevelAsync(well.Id, Level(completion.Id, 3, 4180));
                Levels(added).ShouldBe(1);
                var id = added.Wellbores.Single().Completions.Single().FluidLevels.Single().Id;

                var changed = await Detail.UpdateFluidLevelAsync(well.Id, id, Level(completion.Id, 3, 4200));
                changed.Wellbores.Single().Completions.Single().FluidLevels.Single().Depth.ShouldBe(4200);

                Levels(await Detail.DeleteFluidLevelAsync(well.Id, id)).ShouldBe(0);
            }
        });
    }

    [Fact]
    public async Task With_field_entry_and_no_edit_the_location_is_changed_and_nothing_else()
    {
        var tenant = await NewTenantAsync("fe-location");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, _) = await AddWellAsync(b, "1");
            var boreId = well.Wellbores.Single().Id;
            await Wells.UpdateWellboreAsync(well.Id, boreId, new SaveWellboreDto { Name = "Original hole", TotalDepth = 6240, PlugBackDepth = 6180, GeneralLocation = "old" });

            using (Permissions.Deny(Edit, Delete))
            {
                var bore = (await Wells.UpdateWellboreLocationAsync(well.Id, boreId, Location())).Wellbores.Single();
                bore.GeneralLocation.ShouldBe("4 mi NE of Loco Hills");
                bore.DrivingDirections.ShouldBe("Lease road north 1.2 mi, second cattle guard, east.");
                (bore.Name, bore.TotalDepth, bore.PlugBackDepth).ShouldBe(("Original hole", 6240m, 6180m));
            }
        });
    }

    [Fact]
    public async Task An_empty_location_is_saved_empty()
    {
        var tenant = await NewTenantAsync("fe-empty");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, _) = await AddWellAsync(b, "1");
            var boreId = well.Wellbores.Single().Id;
            await Wells.UpdateWellboreLocationAsync(well.Id, boreId, Location());

            var bore = (await Wells.UpdateWellboreLocationAsync(well.Id, boreId, Location(null, " "))).Wellbores.Single();
            bore.GeneralLocation.ShouldBeNull();
            bore.DrivingDirections.ShouldBeNull();
        });
    }

    [Fact]
    public async Task With_field_entry_and_no_edit_everything_else_on_a_well_is_refused()
    {
        var tenant = await NewTenantAsync("fe-refused");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var boreId = well.Wellbores.Single().Id;
            var id = well.Id;

            using (Permissions.Deny(Edit, Delete))
            {
                await Refused(() => Wells.UpdateWellboreAsync(id, boreId, new SaveWellboreDto { TotalDepth = 100 }));
                await Refused(() => Wells.AddWellboreAsync(id, new SaveWellboreDto()));
                await Refused(() => Wells.UpdateAsync(id, new UpdateWellDto { LeaseId = b.LeaseId, WellNumber = "1", State = "NM" }));
                await Refused(() => Wells.RecordChangeAsync(id, completion.Id, new SaveAssignmentDto { EffectiveDate = Day(1), StatusId = b.ShutIn, ClassId = b.Oil }));
                await Refused(() => Detail.RunStringAsync(id, new RunStringDto { WellboreId = boreId, StringTypeId = Guid.NewGuid(), RunDate = Day(5) }));
                await Refused(() => Detail.AddPerforationAsync(id, new SavePerforationDto { CompletionId = completion.Id, Top = 100, Bottom = 110 }));
                await Refused(() => Detail.AddPlugAsync(id, new SavePlugDto { WellboreId = boreId, PlugTypeId = Guid.NewGuid(), Top = 100 }));
                await Refused(() => Detail.AddFormationTopAsync(id, new SaveFormationTopDto { WellboreId = boreId, FormationId = Guid.NewGuid(), Top = 100 }));
                await Refused(() => Detail.AddSurveyAsync(id, new SaveSurveyDto { WellboreId = boreId, SurveyDate = Day(5) }));
                await Refused(() => Wells.DeleteAsync(id));
            }
        });
    }

    [Fact]
    public async Task With_edit_and_no_field_entry_everything_works_as_before()
    {
        var tenant = await NewTenantAsync("fe-edit");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var boreId = well.Wellbores.Single().Id;

            using (Permissions.Deny(Field))
            {
                var added = await Detail.AddFluidLevelAsync(well.Id, Level(completion.Id, 3, 4180));
                var id = added.Wellbores.Single().Completions.Single().FluidLevels.Single().Id;
                await Detail.UpdateFluidLevelAsync(well.Id, id, Level(completion.Id, 3, 4200));
                (await Wells.UpdateWellboreLocationAsync(well.Id, boreId, Location())).Wellbores.Single().GeneralLocation.ShouldNotBeNull();
                (await Wells.UpdateWellboreAsync(well.Id, boreId, new SaveWellboreDto { TotalDepth = 6240 })).Wellbores.Single().TotalDepth.ShouldBe(6240);
                Levels(await Detail.DeleteFluidLevelAsync(well.Id, id)).ShouldBe(0);
            }
        });
    }

    [Fact]
    public async Task Deleting_a_fluid_level_needs_field_entry_or_delete()
    {
        var tenant = await NewTenantAsync("fe-delete");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            async Task<Guid> AddAsync(int daysAgo) =>
                (await Detail.AddFluidLevelAsync(well.Id, Level(completion.Id, daysAgo, 4000))).Wellbores.Single().Completions.Single().FluidLevels
                .Single(x => x.Date == Day(daysAgo)).Id;
            var first = await AddAsync(5);
            var second = await AddAsync(4);

            // Someone who may edit wells but not delete them cannot delete a fluid level, as before.
            using (Permissions.Deny(Field, Delete))
            {
                await Refused(() => Detail.DeleteFluidLevelAsync(well.Id, first));
            }

            using (Permissions.Deny(Field))
            {
                Levels(await Detail.DeleteFluidLevelAsync(well.Id, first)).ShouldBe(1);
            }

            using (Permissions.Deny(Delete, Edit))
            {
                Levels(await Detail.DeleteFluidLevelAsync(well.Id, second)).ShouldBe(0);
            }
        });
    }

    [Fact]
    public async Task With_neither_all_of_it_is_refused()
    {
        var tenant = await NewTenantAsync("fe-neither");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (well, completion) = await AddWellAsync(b, "1");
            var boreId = well.Wellbores.Single().Id;
            var level = (await Detail.AddFluidLevelAsync(well.Id, Level(completion.Id, 3, 4180))).Wellbores.Single().Completions.Single().FluidLevels.Single().Id;

            using (Permissions.Deny(Field, Edit, Delete))
            {
                await Refused(() => Detail.AddFluidLevelAsync(well.Id, Level(completion.Id, 2, 4100)));
                await Refused(() => Detail.UpdateFluidLevelAsync(well.Id, level, Level(completion.Id, 3, 4200)));
                await Refused(() => Detail.DeleteFluidLevelAsync(well.Id, level));
                await Refused(() => Wells.UpdateWellboreLocationAsync(well.Id, boreId, Location()));
                Levels(await Detail.GetAsync(well.Id)).ShouldBe(1);
            }
        });
    }

    [Fact]
    public async Task A_limited_user_with_field_entry_is_refused_outside_their_access()
    {
        var tenant = await NewTenantAsync("fe-limited");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var (mine, mineC) = await AddWellAsync(b, "1");
            var (theirs, theirsC) = await AddWellAsync(b, "2", new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id), leaseId: b.Lease2Id);
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, b.RouteId));

            using (Permissions.Deny(Edit, Delete))
            {
                await AsUserAsync(user, async () =>
                {
                    Levels(await Detail.AddFluidLevelAsync(mine.Id, Level(mineC.Id, 3, 4180))).ShouldBe(1);
                    await Wells.UpdateWellboreLocationAsync(mine.Id, mine.Wellbores.Single().Id, Location());

                    await Should.ThrowAsync<EntityNotFoundException>(() => Detail.AddFluidLevelAsync(theirs.Id, Level(theirsC.Id, 3, 4180)));
                    await Should.ThrowAsync<EntityNotFoundException>(() => Wells.UpdateWellboreLocationAsync(theirs.Id, theirs.Wellbores.Single().Id, Location()));
                });
            }
        });
    }
}
