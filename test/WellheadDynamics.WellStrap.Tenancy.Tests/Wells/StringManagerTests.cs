using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells;

public class StringManagerTests : WellDetailTestBase
{
    private IListsAppService Lists => GetRequiredService<IListsAppService>();

    private async Task ShouldRefuseAsync(Func<Task> action, string code)
    {
        (await Should.ThrowAsync<BusinessException>(action)).Code.ShouldBe(code);
    }

    [Fact]
    public async Task Tubing_needs_a_completion_and_casing_must_not_have_one()
    {
        var tenant = await NewTenantAsync("sm-owner");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await ShouldRefuseAsync(() => RunAsync(d, d.Tubing, "2024-01-01"), "WellStrap:Strings:CompletionRequired");
            await ShouldRefuseAsync(() => RunAsync(d, d.Surface, "2024-01-01", onCompletion: true), "WellStrap:Strings:CompletionNotAllowed");
            (await RunAsync(d, d.Tubing, "2024-01-01", onCompletion: true)).Kind.ShouldBe(StringKind.Tubing);
            (await RunAsync(d, d.Surface, "2024-01-01")).CompletionId.ShouldBeNull();
        });
    }

    [Fact]
    public async Task Completion_must_belong_to_the_wellbore()
    {
        var tenant = await NewTenantAsync("sm-comp");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var (_, otherCompletion) = await AddWellAsync(d.Basics, "2");
            await ShouldRefuseAsync(
                () => RunAsync(d, d.Tubing, "2024-01-01", completionId: otherCompletion.Id),
                "WellStrap:Strings:CompletionNotInWellbore");
        });
    }

    [Fact]
    public async Task A_second_tubing_string_while_the_first_is_in_the_hole_is_refused()
    {
        var tenant = await NewTenantAsync("sm-second");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await RunAsync(d, d.Tubing, "2024-01-01", onCompletion: true);
            await ShouldRefuseAsync(() => RunAsync(d, d.Tubing, "2025-01-01", onCompletion: true), "WellStrap:Strings:OverlapsAnotherString");
            await ShouldRefuseAsync(() => RunAsync(d, d.Tubing, "2020-01-01", onCompletion: true), "WellStrap:Strings:OverlapsAnotherString");
        });
    }

    [Fact]
    public async Task Pulling_and_rerunning_on_the_same_day_is_allowed()
    {
        var tenant = await NewTenantAsync("sm-sameday");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var first = await RunAsync(d, d.Tubing, "2024-01-01", onCompletion: true);
            await Strings.PullAsync(first, new DateOnly(2026, 5, 10));
            await StringRepository.UpdateAsync(first, autoSave: true);

            var second = await RunAsync(d, d.Tubing, "2026-05-10", onCompletion: true);
            second.IsInHoleOn(new DateOnly(2026, 5, 10)).ShouldBeTrue();
            first.IsInHoleOn(new DateOnly(2026, 5, 10)).ShouldBeFalse();

            // Un-pulling the first would put two strings in the hole on 2026-05-11.
            await ShouldRefuseAsync(
                () => Strings.ChangeAsync(first, first.StringTypeId, first.RunDate, new DateOnly(2026, 5, 12), 0),
                "WellStrap:Strings:OverlapsAnotherString");
        });
    }

    [Fact]
    public async Task A_string_run_into_a_gap_between_two_others_may_not_overlap_either()
    {
        var tenant = await NewTenantAsync("sm-gap");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var first = await RunAsync(d, d.Tubing, "2020-01-01", onCompletion: true);
            await Strings.PullAsync(first, new DateOnly(2021, 1, 1));
            await StringRepository.UpdateAsync(first, autoSave: true);
            await RunAsync(d, d.Tubing, "2023-01-01", onCompletion: true);

            // A string with no pulled date runs on for ever, into the 2023 string.
            await ShouldRefuseAsync(() => RunAsync(d, d.Tubing, "2022-01-01", onCompletion: true), "WellStrap:Strings:OverlapsAnotherString");

            await ShouldRefuseAsync(() => RunAsync(d, d.Tubing, "2021-01-01", onCompletion: true), "WellStrap:Strings:OverlapsAnotherString");

            // The first string's dates may move within the gap but not into the 2023 string.
            await Strings.ChangeAsync(first, first.StringTypeId, new DateOnly(2020, 1, 1), new DateOnly(2023, 1, 1), 0);
            await ShouldRefuseAsync(
                () => Strings.ChangeAsync(first, first.StringTypeId, new DateOnly(2020, 1, 1), new DateOnly(2023, 1, 2), 0),
                "WellStrap:Strings:OverlapsAnotherString");
        });
    }

    [Fact]
    public async Task Surface_and_production_casing_may_be_in_the_hole_together()
    {
        var tenant = await NewTenantAsync("sm-types");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await RunAsync(d, d.Surface, "2012-03-01");
            await RunAsync(d, d.Production, "2012-03-10");
            await RunAsync(d, d.Liner, "2012-03-20", topDepth: 8100);
            (await StringRepository.GetCountAsync()).ShouldBe(3);
        });
    }

    [Fact]
    public async Task Tubing_in_two_completions_of_one_wellbore_do_not_conflict()
    {
        var tenant = await NewTenantAsync("sm-twocomp");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var second = await GetRequiredService<CompletionManager>().CreateAsync(
                d.Well, d.WellboreId, "Upper", new DateOnly(2020, 1, 1), d.Basics.ActiveValues);
            await GetRequiredService<IRepository<Completion, Guid>>().InsertAsync(second, autoSave: true);

            await RunAsync(d, d.Tubing, "2024-01-01", onCompletion: true);
            await RunAsync(d, d.Tubing, "2024-01-01", completionId: second.Id);
            (await StringRepository.GetCountAsync()).ShouldBe(2);
        });
    }

    [Fact]
    public async Task Rerunning_can_copy_the_previous_strings_components()
    {
        var tenant = await NewTenantAsync("sm-copy");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var first = await RunAsync(d, d.Tubing, "2024-01-01", onCompletion: true);
            await Strings.AddComponentAsync(first, new ComponentValues(d.TubingPipe, 280, 8700, 2.875m, 2.441m, 6.5m, "J-55"));
            await Strings.AddComponentAsync(first, new ComponentValues(d.Packer, 1, 6.5m, Comments: "set in compression"));
            await Strings.PullAsync(first, new DateOnly(2026, 5, 10));
            await StringRepository.UpdateAsync(first, autoSave: true);

            var second = await RunAsync(d, d.Tubing, "2026-05-12", onCompletion: true, copyFrom: first.Id);

            second.Components.OrderBy(x => x.Sequence).Select(x => x.ToValues())
                .ShouldBe(first.Components.OrderBy(x => x.Sequence).Select(x => x.ToValues()));
            second.Components.Select(x => x.Id).Intersect(first.Components.Select(x => x.Id)).ShouldBeEmpty();
            second.BottomDepth.ShouldBe(8706.5m);

            // Copying casing into a tubing string makes no sense.
            var casing = await RunAsync(d, d.Surface, "2012-01-01");
            await Strings.PullAsync(second, new DateOnly(2026, 6, 1));
            await StringRepository.UpdateAsync(second, autoSave: true);
            await ShouldRefuseAsync(
                () => RunAsync(d, d.Tubing, "2026-06-02", onCompletion: true, copyFrom: casing.Id),
                "WellStrap:Strings:KindMismatch");
        });
    }

    [Fact]
    public async Task Casing_component_in_a_tubing_string_is_refused_and_in_a_liner_is_allowed()
    {
        var tenant = await NewTenantAsync("sm-kind");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var tubing = await RunAsync(d, d.Tubing, "2024-01-01", onCompletion: true);
            await ShouldRefuseAsync(
                () => Strings.AddComponentAsync(tubing, new ComponentValues(d.CasingPipe, 1, 100)),
                "WellStrap:Strings:KindMismatch");

            var liner = await RunAsync(d, d.Liner, "2012-03-20", topDepth: 8100);
            await Strings.AddComponentAsync(liner, new ComponentValues(d.CasingPipe, 60, 2400, 4.5m));
            await ShouldRefuseAsync(
                () => Strings.AddComponentAsync(liner, new ComponentValues(d.TubingPipe, 1, 100)),
                "WellStrap:Strings:KindMismatch");
            await ShouldRefuseAsync(
                () => Strings.AddComponentAsync(liner, new ComponentValues(Guid.NewGuid(), 1, 100)),
                "WellStrap:Detail:UnknownReference");
        });
    }

    [Fact]
    public async Task Changing_a_strings_type_to_another_kind_with_components_is_refused()
    {
        var tenant = await NewTenantAsync("sm-change");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var casing = await RunAsync(d, d.Surface, "2012-03-01");
            await Strings.AddComponentAsync(casing, new ComponentValues(d.CasingPipe, 10, 450, 9.625m));

            await ShouldRefuseAsync(
                () => Strings.ChangeAsync(casing, d.Liner, casing.RunDate, null, 0),
                "WellStrap:Strings:KindChangeWithComponents");

            // Surface to production casing is the same kind, so the components still belong.
            await Strings.ChangeAsync(casing, d.Production, casing.RunDate, null, 0);
            casing.StringTypeId.ShouldBe(d.Production);
        });
    }

    [Fact]
    public async Task Pulled_date_before_run_date_or_in_the_future_is_refused()
    {
        var tenant = await NewTenantAsync("sm-dates");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var tubing = await RunAsync(d, d.Tubing, "2024-06-01", onCompletion: true);
            var tomorrow = DateOnly.FromDateTime(DateTime.Now.AddDays(2));

            await ShouldRefuseAsync(() => Strings.PullAsync(tubing, new DateOnly(2024, 5, 31)), "WellStrap:Strings:PulledBeforeRun");
            await ShouldRefuseAsync(() => Strings.PullAsync(tubing, tomorrow), "WellStrap:Detail:FutureDate");
            await ShouldRefuseAsync(
                () => Strings.RunAsync(d.Well, d.WellboreId, null, d.Surface, tomorrow, 0),
                "WellStrap:Detail:FutureDate");
            await ShouldRefuseAsync(() => RunAsync(d, d.Surface, "2012-01-01", topDepth: 70000), "WellStrap:Detail:InvalidDepth");
        });
    }

    [Fact]
    public async Task String_type_and_component_type_in_use_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("sm-inuse");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var casing = await RunAsync(d, d.Surface, "2012-03-01");
            await Strings.AddComponentAsync(casing, new ComponentValues(d.CasingPipe, 10, 450));
            await StringRepository.UpdateAsync(casing, autoSave: true);

            await ShouldRefuseAsync(() => Lists.DeleteStringTypeAsync(d.Surface), "WellStrap:Lists:InUse");
            await ShouldRefuseAsync(() => Lists.DeleteComponentTypeAsync(d.CasingPipe), "WellStrap:Lists:InUse");
            await ShouldRefuseAsync(
                () => Lists.UpdateStringTypeAsync(d.Surface, new SaveStringTypeDto { Code = "SURF", Name = "Surface casing", Kind = StringKind.Tubing }),
                "WellStrap:Lists:KindInUse");
            await Lists.DeleteStringTypeAsync(d.Rods);
            await Lists.DeleteComponentTypeAsync(d.FloatShoe);

            // An inactive type is refused for a new component and kept on one that already uses it.
            await Lists.UpdateComponentTypeAsync(d.CasingPipe, new SaveComponentTypeDto { Name = "Casing", Kind = StringKind.Casing, IsMainPipe = true, IsActive = false });
            await ShouldRefuseAsync(
                () => Strings.AddComponentAsync(casing, new ComponentValues(d.CasingPipe, 1, 40)),
                "WellStrap:Detail:InactiveReference");
            await Strings.ChangeComponentAsync(casing, casing.Components.Single().Id, new ComponentValues(d.CasingPipe, 11, 495));
            casing.BottomDepth.ShouldBe(495);
        });
    }
}
