using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.PumpingUnits;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.PumpingUnits;

public class PumpingUnitsAccessTests : PumpingUnitServiceTestBase
{
    private record Site(Basics B, Well Well, Completion Completion, PumpingUnitDto Unit, Guid InspectionId);

    private async Task<Site> SeedAsync()
    {
        var b = await SeedBasicsAsync();
        var (well, completion) = await AddWellAsync(b, "1");
        var unit = Current(await Service.CreateAsync(well.Id, SaveFull(completion.Id, D(2019, 3, 4))), completion.Id);
        unit = Current(await Service.AddInspectionAsync(unit.Id, Visit(D(2024, 1, 1))), completion.Id);
        return new Site(b, well, completion, unit, unit.Inspections.Single().Id);
    }

    /// <summary>Every method that changes a unit, and every one that changes an inspection.</summary>
    private (Func<Task>[] Unit, Func<Task>[] Inspection, Func<Task> DeleteInspection) Calls(Site s) => (
        new Func<Task>[]
        {
            () => Service.CreateAsync(s.Well.Id, Save(s.Completion.Id, D(2000, 1, 1), D(2001, 1, 1))),
            () => Service.UpdateAsync(s.Unit.Id, SaveFull(s.Completion.Id, D(2019, 3, 4))),
            () => Service.TakeOffAsync(s.Unit.Id, new TakeOffDto { TakenOff = Today }),
            () => Service.DeleteAsync(s.Unit.Id)
        },
        new Func<Task>[]
        {
            () => Service.AddInspectionAsync(s.Unit.Id, Visit(D(2025, 1, 1))),
            () => Service.UpdateInspectionAsync(s.InspectionId, Visit(D(2024, 1, 2)))
        },
        () => Service.DeleteInspectionAsync(s.InspectionId));

    [Fact]
    public async Task Edit_wells_is_needed_for_a_unit_and_wells_to_see_one()
    {
        var tenant = await NewTenantAsync("pua-edit");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            var calls = Calls(s);
            using (Permissions.Deny(WellStrapPermissions.Wells.Edit, WellStrapPermissions.Wells.FieldEntry))
            {
                (await Service.GetForWellAsync(s.Well.Id)).Completions.Single().Current.ShouldNotBeNull();
                foreach (var call in calls.Unit.Concat(calls.Inspection).Append(calls.DeleteInspection))
                {
                    await Should.ThrowAsync<AbpAuthorizationException>(call);
                }
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Service.GetForWellAsync(s.Well.Id));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Service.GetSuggestionsAsync());
            }
        });
    }

    [Fact]
    public async Task Field_entry_can_add_and_change_an_inspection_but_not_delete_it_or_touch_the_unit()
    {
        var tenant = await NewTenantAsync("pua-field");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            var calls = Calls(s);
            using (Permissions.Deny(WellStrapPermissions.Wells.Edit))
            {
                foreach (var call in calls.Unit.Append(calls.DeleteInspection))
                {
                    await Should.ThrowAsync<AbpAuthorizationException>(call);
                }

                foreach (var call in calls.Inspection)
                {
                    await call();
                }
            }

            Current(await Service.GetForWellAsync(s.Well.Id), s.Completion.Id).Inspections.Select(x => x.Date).ShouldBe(new[] { D(2025, 1, 1), D(2024, 1, 2) });
        });
    }

    [Fact]
    public async Task A_limited_user_cannot_read_or_change_units_of_a_well_outside_access()
    {
        var tenant = await NewTenantAsync("pua-limited");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            var (theirs, theirCompletion) = await AddWellAsync(s.B, "2", s.B.ActiveValues with { RouteId = s.B.Route2Id, ForemanId = s.B.Foreman2Id });
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, s.B.Route2Id));
            var calls = Calls(s);

            await AsUserAsync(user, async () =>
            {
                foreach (var call in calls.Unit.Concat(calls.Inspection).Append(calls.DeleteInspection).Append(() => Service.GetForWellAsync(s.Well.Id)))
                {
                    var refusal = await Should.ThrowAsync<EntityNotFoundException>(call);
                    (refusal.EntityType, refusal.Id).ShouldBe((typeof(Well), (object)s.Well.Id));
                }

                // Their own well is theirs to work on, and a completion of the other well cannot be slipped in.
                (await Should.ThrowAsync<Volo.Abp.BusinessException>(() => Service.CreateAsync(theirs.Id, Save(s.Completion.Id, D(2019, 3, 4)))))
                    .Code.ShouldBe("WellStrap:PumpingUnit:CompletionNotOfWell");
                var mine = SaveFull(theirCompletion.Id, D(2019, 3, 4));
                mine.Maker = "Tamarack";
                Current(await Service.CreateAsync(theirs.Id, mine), theirCompletion.Id).Maker.ShouldBe("Tamarack");

                // Suggestions come only from wells they can see.
                (await Service.GetSuggestionsAsync()).Makers.ShouldBe(new[] { "Tamarack" });
                return true;
            });

            // Nothing of the first well was changed.
            var unit = Current(await Service.GetForWellAsync(s.Well.Id), s.Completion.Id);
            (unit.TakenOff, unit.Inspections.Select(x => x.Date).Single()).ShouldBe((null, D(2024, 1, 1)));
        });
    }

    [Fact]
    public async Task A_unit_or_inspection_that_does_not_exist_is_not_found()
    {
        var tenant = await NewTenantAsync("pua-missing");
        await InTenantAsync(tenant, async () =>
        {
            await SeedAsync();
            await Should.ThrowAsync<EntityNotFoundException>(() => Service.UpdateAsync(Guid.NewGuid(), Save(Guid.NewGuid(), D(2019, 3, 4))));
            await Should.ThrowAsync<EntityNotFoundException>(() => Service.AddInspectionAsync(Guid.NewGuid(), Visit(D(2024, 1, 1))));
            await Should.ThrowAsync<EntityNotFoundException>(() => Service.DeleteInspectionAsync(Guid.NewGuid()));
        });
    }
}
