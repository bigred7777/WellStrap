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

public class WellDetailAppServiceTests : WellDetailTestBase
{
    private IWellDetailAppService Service => GetRequiredService<IWellDetailAppService>();
    private IWellsAppService Wells => GetRequiredService<IWellsAppService>();
    private IListsAppService Lists => GetRequiredService<IListsAppService>();

    private static DateOnly Day(string value) => DateOnly.Parse(value);

    /// <summary>Surface casing with a shoe, tubing with a packer, and one of every other record.</summary>
    private async Task<WellDetailDto> FillAsync(Detail d)
    {
        var id = d.Well.Id;
        var afterCasing = await Service.RunStringAsync(id, new RunStringDto { WellboreId = d.WellboreId, StringTypeId = d.Surface, RunDate = Day("2012-03-01") });
        var casingId = afterCasing.Wellbores[0].Strings.Single().Id;
        await Service.AddComponentAsync(id, casingId, new SaveComponentDto { ComponentTypeId = d.CasingPipe, Quantity = 10, Length = 450, OutsideDiameter = 9.625m, InsideDiameter = 8.921m });
        await Service.AddComponentAsync(id, casingId, new SaveComponentDto { ComponentTypeId = d.FloatShoe, Length = 1.5m });

        var afterTubing = await Service.RunStringAsync(id, new RunStringDto
        {
            WellboreId = d.WellboreId, CompletionId = d.CompletionId, StringTypeId = d.Tubing, RunDate = Day("2012-04-01")
        });
        var tubingId = afterTubing.Wellbores[0].Completions[0].Strings.Single().Id;
        await Service.AddComponentAsync(id, tubingId, new SaveComponentDto { ComponentTypeId = d.TubingPipe, Quantity = 280, Length = 8700, OutsideDiameter = 2.875m });

        await Service.AddHoleSectionAsync(id, new SaveHoleSectionDto { WellboreId = d.WellboreId, Top = 0, Bottom = 460, Diameter = 12.25m });
        await Service.AddCementJobAsync(id, new SaveCementJobDto
        {
            WellboreId = d.WellboreId, StringId = casingId, Top = 0, Bottom = 451.5m, TopMethodId = d.Circulated,
            Stages = { new CementStageDto { Kind = CementStageKind.Lead, Sacks = 300 }, new CementStageDto { Kind = CementStageKind.Tail, Sacks = 150 } }
        });
        await Service.AddPerforationAsync(id, new SavePerforationDto { CompletionId = d.CompletionId, Top = 8650, Bottom = 8700, OpenedDate = Day("2012-04-05") });
        await Service.AddPlugAsync(id, new SavePlugDto { WellboreId = d.WellboreId, PlugTypeId = d.BridgePlug, Top = 8900, SetDate = Day("2020-06-01") });
        await Service.AddFormationTopAsync(id, new SaveFormationTopDto { WellboreId = d.WellboreId, FormationId = d.FormationId, Top = 4350 });
        return await Service.AddFluidLevelAsync(id, new SaveFluidLevelDto { CompletionId = d.CompletionId, Date = Day("2026-03-04"), Depth = 6200 });
    }

    [Fact]
    public async Task A_well_with_no_downhole_records_returns_empty_lists()
    {
        var tenant = await NewTenantAsync("wd-empty");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var detail = await Service.GetAsync(d.Well.Id);

            detail.WellId.ShouldBe(d.Well.Id);
            detail.AsOf.ShouldBe(DateOnly.FromDateTime(DateTime.Now));
            var bore = detail.Wellbores.Single();
            bore.Strings.ShouldBeEmpty();
            bore.HoleSections.ShouldBeEmpty();
            bore.CementJobs.ShouldBeEmpty();
            bore.Plugs.ShouldBeEmpty();
            bore.FormationTops.ShouldBeEmpty();
            var completion = bore.Completions.Single();
            completion.Strings.ShouldBeEmpty();
            completion.Perforations.ShouldBeEmpty();
            completion.FluidLevels.ShouldBeEmpty();
            detail.Warnings.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Detail_groups_casing_under_the_wellbore_and_tubing_under_the_completion()
    {
        var tenant = await NewTenantAsync("wd-groups");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var detail = await FillAsync(d);

            var bore = detail.Wellbores.Single();
            bore.Strings.Single().StringType.Name.ShouldBe("Surface casing");
            bore.Strings.Single().Kind.ShouldBe(StringKind.Casing);
            bore.Completions.Single().Strings.Single().StringType.Code.ShouldBe("TBG");
            bore.HoleSections.Single().Diameter.ShouldBe(12.25m);
            bore.Plugs.Single().PlugType.Name.ShouldBe("Cast iron bridge plug");
            bore.FormationTops.Single().Formation.Name.ShouldBe("San Andres");
            bore.Completions.Single().Perforations.Single().IsOpen.ShouldBeTrue();
            bore.Completions.Single().FluidLevels.Single().Depth.ShouldBe(6200);
        });
    }

    [Fact]
    public async Task The_detail_returns_each_component_and_plug_symbol()
    {
        var tenant = await NewTenantAsync("wd-symbols");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var bore = (await FillAsync(d)).Wellbores[0];

            bore.Strings.Single().Components.Select(x => x.Symbol).ShouldBe(new[] { ComponentSymbol.Pipe, ComponentSymbol.Shoe });
            bore.Completions[0].Strings.Single().Components.Single().Symbol.ShouldBe(ComponentSymbol.Pipe);
            bore.Plugs.Single().Symbol.ShouldBe(PlugSymbol.BridgePlug);
        });
    }

    [Fact]
    public async Task The_detail_returns_plug_back_depth_kick_off_point_parent_and_depth_reference()
    {
        var tenant = await NewTenantAsync("wd-borefields");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var wells = GetRequiredService<IWellsAppService>();
            await wells.UpdateWellboreAsync(d.Well.Id, d.WellboreId, new SaveWellboreDto
            {
                TotalDepth = 9000, PlugBackDepth = 8950, KellyBushingHeight = 14, DepthReference = DepthReference.KellyBushing
            });
            await wells.AddWellboreAsync(d.Well.Id, new SaveWellboreDto { Name = "ST1", ParentWellboreId = d.WellboreId, KickOffPoint = 6100 });

            var detail = await Service.GetAsync(d.Well.Id);

            var first = detail.Wellbores[0];
            (first.TotalDepth, first.PlugBackDepth, first.KellyBushingHeight, first.DepthReference, first.ParentWellboreId, first.KickOffPoint)
                .ShouldBe((9000m, 8950m, 14m, DepthReference.KellyBushing, null, null));
            (detail.Wellbores[1].ParentWellboreId, detail.Wellbores[1].KickOffPoint).ShouldBe((d.WellboreId, 6100m));
        });
    }

    [Fact]
    public async Task Components_come_back_in_order_with_computed_depths()
    {
        var tenant = await NewTenantAsync("wd-depths");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var casing = (await FillAsync(d)).Wellbores[0].Strings.Single();

            casing.Components.Select(x => (x.Sequence, x.ComponentType.Name, x.Top, x.Bottom)).ShouldBe(new[]
            {
                (1, "Casing", 0m, 450m), (2, "Float shoe", 450m, 451.5m)
            });
            casing.Components[0].IsMainPipe.ShouldBeTrue();
            casing.Components[1].IsMainPipe.ShouldBeFalse();
            casing.BottomDepth.ShouldBe(451.5m);
        });
    }

    [Fact]
    public async Task As_of_a_past_date_marks_which_strings_perforations_and_plugs_were_in_the_hole()
    {
        var tenant = await NewTenantAsync("wd-asof");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await FillAsync(d);

            var early = await Service.GetAsync(d.Well.Id, Day("2012-03-15"));
            early.AsOf.ShouldBe(Day("2012-03-15"));
            early.Wellbores[0].Strings.Single().IsInHole.ShouldBeTrue();
            early.Wellbores[0].Completions[0].Strings.Single().IsInHole.ShouldBeFalse();
            early.Wellbores[0].Completions[0].Perforations.Single().IsOpen.ShouldBeFalse();
            early.Wellbores[0].Plugs.Single().IsInHole.ShouldBeFalse();

            var now = await Service.GetAsync(d.Well.Id);
            now.Wellbores[0].Completions[0].Strings.Single().IsInHole.ShouldBeTrue();
            now.Wellbores[0].Plugs.Single().IsInHole.ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Pull_then_run_with_copy_gives_a_new_string_with_the_same_components()
    {
        var tenant = await NewTenantAsync("wd-rerun");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var old = (await FillAsync(d)).Wellbores[0].Completions[0].Strings.Single();

            await Service.PullStringAsync(d.Well.Id, old.Id, new PullStringDto { PulledDate = Day("2026-05-10") });
            var after = await Service.RunStringAsync(d.Well.Id, new RunStringDto
            {
                WellboreId = d.WellboreId, CompletionId = d.CompletionId, StringTypeId = d.Tubing, RunDate = Day("2026-05-10"),
                CopyComponentsFromStringId = old.Id
            });

            var strings = after.Wellbores[0].Completions[0].Strings;
            strings.Count.ShouldBe(2);
            // Newest first.
            strings[0].RunDate.ShouldBe(Day("2026-05-10"));
            strings[0].IsInHole.ShouldBeTrue();
            strings[1].IsInHole.ShouldBeFalse();
            strings[0].Components.Single().Length.ShouldBe(8700);
            strings[0].Components.Single().Id.ShouldNotBe(old.Components.Single().Id);

            (await Should.ThrowAsync<BusinessException>(() => Service.RunStringAsync(d.Well.Id, new RunStringDto
            {
                WellboreId = d.WellboreId, CompletionId = d.CompletionId, StringTypeId = d.Tubing, RunDate = Day("2026-06-01")
            }))).Code.ShouldBe("WellStrap:Strings:OverlapsAnotherString");
        });
    }

    [Fact]
    public async Task Moving_a_component_changes_the_depths_in_the_answer()
    {
        var tenant = await NewTenantAsync("wd-move");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var casing = (await FillAsync(d)).Wellbores[0].Strings.Single();
            var shoe = casing.Components[1];

            var moved = await Service.MoveComponentAsync(d.Well.Id, casing.Id, shoe.Id, new MoveComponentDto { ToSequence = 1 });
            moved.Wellbores[0].Strings.Single().Components.Select(x => (x.ComponentType.Name, x.Top)).ShouldBe(new[]
            {
                ("Float shoe", 0m), ("Casing", 1.5m)
            });

            var inserted = await Service.AddComponentAsync(d.Well.Id, casing.Id,
                new SaveComponentDto { ComponentTypeId = d.FloatShoe, Length = 2, AtSequence = 2 });
            inserted.Wellbores[0].Strings.Single().Components.Select(x => x.Sequence).ShouldBe(new[] { 1, 2, 3 });
            inserted.Wellbores[0].Strings.Single().BottomDepth.ShouldBe(453.5m);

            var removed = await Service.DeleteComponentAsync(d.Well.Id, casing.Id, shoe.Id);
            removed.Wellbores[0].Strings.Single().Components.Select(x => x.Sequence).ShouldBe(new[] { 1, 2 });
        });
        // Read back in a fresh unit of work: the order was really saved.
        await InTenantAsync(tenant, async () =>
        {
            var wells = await GetRequiredService<IRepository<Well, Guid>>().GetListAsync();
            var casing = (await Service.GetAsync(wells.Single().Id)).Wellbores[0].Strings.Single();
            casing.Components.Select(x => (x.Sequence, x.Length)).ShouldBe(new[] { (1, 2m), (2, 450m) });
        });
    }

    [Fact]
    public async Task Cement_job_saves_and_returns_its_stages_in_order()
    {
        var tenant = await NewTenantAsync("wd-cement");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var job = (await FillAsync(d)).Wellbores[0].CementJobs.Single();

            job.Stages.Select(x => (x.Kind, x.Sacks)).ShouldBe(new[] { (CementStageKind.Lead, (int?)300), (CementStageKind.Tail, (int?)150) });
            job.String!.Name.ShouldBe("Surface casing");
            job.TopMethod!.Name.ShouldBe("Circulated");

            var updated = await Service.UpdateCementJobAsync(d.Well.Id, job.Id, new SaveCementJobDto
            {
                WellboreId = d.WellboreId, Top = 0, Bottom = 451.5m, Stages = { new CementStageDto { Kind = CementStageKind.Tail, Sacks = 500 } }
            });
            var after = updated.Wellbores[0].CementJobs.Single();
            after.Stages.Single().Sacks.ShouldBe(500);
            after.String.ShouldBeNull();
        });
    }

    [Fact]
    public async Task Every_reference_is_named_and_marks_inactive_entries()
    {
        var tenant = await NewTenantAsync("wd-refs");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await FillAsync(d);
            await Lists.UpdatePlugTypeAsync(d.BridgePlug, new SavePlugTypeDto { Name = "Bridge plug (old)", IsActive = false });

            var plugType = (await Service.GetAsync(d.Well.Id)).Wellbores[0].Plugs.Single().PlugType;
            plugType.Name.ShouldBe("Bridge plug (old)");
            plugType.IsActive.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Deleting_a_completion_removes_its_tubing_perforations_and_fluid_levels()
    {
        var tenant = await NewTenantAsync("wd-delcomp");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await FillAsync(d);
            await Wells.AddCompletionAsync(d.Well.Id, d.WellboreId, new SaveCompletionDto
            {
                FirstAssignment = new SaveAssignmentDto { EffectiveDate = Day("2020-01-01"), StatusId = d.Basics.ShutIn }
            });

            await Wells.DeleteCompletionAsync(d.Well.Id, d.CompletionId);

            var bore = (await Service.GetAsync(d.Well.Id)).Wellbores.Single();
            bore.Completions.Single().Strings.ShouldBeEmpty();
            bore.Strings.Count.ShouldBe(1);
            (await GetRequiredService<IRepository<TubularString, Guid>>().GetCountAsync()).ShouldBe(1);
            (await GetRequiredService<IRepository<Perforation, Guid>>().GetCountAsync()).ShouldBe(0);
            (await GetRequiredService<IRepository<FluidLevel, Guid>>().GetCountAsync()).ShouldBe(0);
            // Its history is gone too, so the status it alone used can be deleted.
            await Lists.DeleteStatusAsync(d.Basics.Active);
        });
    }

    [Fact]
    public async Task Deleting_a_wellbore_removes_its_casing_hole_cement_plugs_and_formation_tops()
    {
        var tenant = await NewTenantAsync("wd-delbore");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var sidetrack = (await Wells.AddWellboreAsync(d.Well.Id, new SaveWellboreDto { Name = "ST1" })).Wellbores[1].Id;
            var id = d.Well.Id;
            var withLiner = await Service.RunStringAsync(id, new RunStringDto { WellboreId = sidetrack, StringTypeId = d.Liner, RunDate = Day("2021-09-01"), TopDepth = 8100 });
            var linerId = withLiner.Wellbores[1].Strings.Single().Id;
            await Service.AddHoleSectionAsync(id, new SaveHoleSectionDto { WellboreId = sidetrack, Top = 8100, Bottom = 10500, Diameter = 6.125m });
            await Service.AddCementJobAsync(id, new SaveCementJobDto { WellboreId = sidetrack, StringId = linerId, Top = 8100, Bottom = 10500 });
            await Service.AddPlugAsync(id, new SavePlugDto { WellboreId = sidetrack, PlugTypeId = d.CementPlug, Top = 10400 });
            await Service.AddFormationTopAsync(id, new SaveFormationTopDto { WellboreId = sidetrack, FormationId = d.FormationId, Top = 8200 });
            await FillAsync(d);

            await Wells.DeleteWellboreAsync(id, sidetrack);

            var detail = await Service.GetAsync(id);
            detail.Wellbores.Count.ShouldBe(1);
            (await GetRequiredService<IRepository<TubularString, Guid>>().GetCountAsync()).ShouldBe(2);
            (await GetRequiredService<IRepository<HoleSection, Guid>>().GetCountAsync()).ShouldBe(1);
            (await GetRequiredService<IRepository<CementJob, Guid>>().GetCountAsync()).ShouldBe(1);
            (await GetRequiredService<IRepository<Plug, Guid>>().GetCountAsync()).ShouldBe(1);
            (await GetRequiredService<IRepository<FormationTop, Guid>>().GetCountAsync()).ShouldBe(1);
            await Lists.DeleteStringTypeAsync(d.Liner);
        });
    }

    [Fact]
    public async Task Deleting_a_well_removes_all_of_it_and_frees_the_list_entries()
    {
        var tenant = await NewTenantAsync("wd-delwell");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await FillAsync(d);

            await Wells.DeleteAsync(d.Well.Id);

            (await GetRequiredService<IRepository<TubularString, Guid>>().GetCountAsync()).ShouldBe(0);
            (await GetRequiredService<IRepository<StringComponent, Guid>>().GetCountAsync()).ShouldBe(0);
            (await GetRequiredService<IRepository<CementStage, Guid>>().GetCountAsync()).ShouldBe(0);
            (await GetRequiredService<IRepository<CompletionAssignment, Guid>>().GetCountAsync()).ShouldBe(0);
            await Lists.DeletePlugTypeAsync(d.BridgePlug);
            await Lists.DeleteCementTopMethodAsync(d.Circulated);
            await Lists.DeleteItemAsync(d.FormationId);
            await Lists.DeleteComponentTypeAsync(d.CasingPipe);
            await Lists.DeleteItemAsync(d.Basics.ForemanId);
        });
    }

    [Fact]
    public async Task Deleting_a_string_leaves_the_cement_job_that_named_it()
    {
        var tenant = await NewTenantAsync("wd-delstring");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var casing = (await FillAsync(d)).Wellbores[0].Strings.Single();

            var after = await Service.DeleteStringAsync(d.Well.Id, casing.Id);

            after.Wellbores[0].Strings.ShouldBeEmpty();
            var job = after.Wellbores[0].CementJobs.Single();
            job.StringId.ShouldBeNull();
            job.Bottom.ShouldBe(451.5m);
            job.TopMethod!.Name.ShouldBe("Circulated");
        });
    }

    [Fact]
    public async Task A_string_deeper_than_total_depth_comes_back_with_a_warning_on_the_strings_tab()
    {
        var tenant = await NewTenantAsync("wd-warning");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var detail = await FillAsync(d);
            // Only surface casing is recorded, so the perforation at 8,650 ft is outside all recorded casing.
            detail.Warnings.Single().Tab.ShouldBe("perforations");
            detail.Warnings.Single().Kind.ShouldBe((int)WellCheckKind.PerforationOutsideCasing);

            await Wells.UpdateWellboreAsync(d.Well.Id, d.WellboreId, new SaveWellboreDto { TotalDepth = 8000 });
            var after = await Service.GetAsync(d.Well.Id);

            var tubing = after.Wellbores[0].Completions[0].Strings.Single();
            var warning = after.Warnings.Single(x => x.RecordId == tubing.Id);
            warning.Tab.ShouldBe("strings");
            warning.Message.ShouldBe("Tubing reaches 8,700 ft, below the wellbore's total depth of 8,000 ft.");
            after.Warnings.Select(x => x.Tab).Distinct().OrderBy(x => x).ShouldBe(new[] { "perforations", "plugs", "strings" });

            // Before the tubing was run there was nothing that deep in the hole.
            (await Service.GetAsync(d.Well.Id, Day("2012-03-15"))).Warnings.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Changes_need_edit_and_deletes_need_delete()
    {
        var tenant = await NewTenantAsync("wd-perms");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var detail = await FillAsync(d);
            var casing = detail.Wellbores[0].Strings.Single();

            using (Permissions.Deny(WellStrapPermissions.Wells.Edit))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() =>
                    Service.AddHoleSectionAsync(d.Well.Id, new SaveHoleSectionDto { WellboreId = d.WellboreId, Top = 460, Bottom = 900, Diameter = 8.75m }));
                await Should.ThrowAsync<AbpAuthorizationException>(() =>
                    Service.PullStringAsync(d.Well.Id, casing.Id, new PullStringDto { PulledDate = Day("2020-01-01") }));
                (await Service.GetAsync(d.Well.Id)).Wellbores[0].HoleSections.Count.ShouldBe(1);
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Delete))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Service.DeleteStringAsync(d.Well.Id, casing.Id));
                await Should.ThrowAsync<AbpAuthorizationException>(() =>
                    Service.DeletePlugAsync(d.Well.Id, detail.Wellbores[0].Plugs.Single().Id));
            }
        });
    }

    [Fact]
    public async Task A_record_id_from_another_well_is_not_found()
    {
        var tenant = await NewTenantAsync("wd-otherwell");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var detail = await FillAsync(d);
            var (other, _) = await AddWellAsync(d.Basics, "2");
            var casing = detail.Wellbores[0].Strings.Single();

            await Should.ThrowAsync<EntityNotFoundException>(() =>
                Service.PullStringAsync(other.Id, casing.Id, new PullStringDto { PulledDate = Day("2020-01-01") }));
            await Should.ThrowAsync<EntityNotFoundException>(() =>
                Service.DeletePlugAsync(other.Id, detail.Wellbores[0].Plugs.Single().Id));
            await Should.ThrowAsync<EntityNotFoundException>(() =>
                Service.UpdateHoleSectionAsync(other.Id, detail.Wellbores[0].HoleSections.Single().Id,
                    new SaveHoleSectionDto { WellboreId = d.WellboreId, Top = 0, Bottom = 10, Diameter = 5 }));
            (await Should.ThrowAsync<BusinessException>(() =>
                    Service.AddPlugAsync(other.Id, new SavePlugDto { WellboreId = d.WellboreId, PlugTypeId = d.CementPlug, Top = 5 })))
                .Code.ShouldBe("WellStrap:Detail:NotInThisWell");
        });
    }
}
