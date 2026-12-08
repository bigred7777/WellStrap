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

public class DownholeRecordsTests : WellDetailTestBase
{
    private DownholeManager Downhole => GetRequiredService<DownholeManager>();
    private IListsAppService Lists => GetRequiredService<IListsAppService>();

    private async Task ShouldRefuseAsync(Func<Task> action, string code)
    {
        (await Should.ThrowAsync<BusinessException>(action)).Code.ShouldBe(code);
    }

    [Fact]
    public async Task Perforation_bottom_may_equal_its_top_but_not_be_above_it()
    {
        var tenant = await NewTenantAsync("dr-perf");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            (await Downhole.AddPerforationAsync(d.Well, d.CompletionId, new PerforationValues(8650, 8650))).WellboreId.ShouldBe(d.WellboreId);
            await ShouldRefuseAsync(
                () => Downhole.AddPerforationAsync(d.Well, d.CompletionId, new PerforationValues(8650, 8600)),
                "WellStrap:Perforations:BottomAboveTop");
            await ShouldRefuseAsync(
                () => Downhole.AddPerforationAsync(d.Well, d.CompletionId, new PerforationValues(8650, 8700, ShotsPerFoot: 120)),
                "WellStrap:Perforations:InvalidShots");
        });
    }

    [Fact]
    public async Task Perforation_closed_before_it_was_opened_is_refused()
    {
        var tenant = await NewTenantAsync("dr-closed");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await ShouldRefuseAsync(
                () => Downhole.AddPerforationAsync(d.Well, d.CompletionId,
                    new PerforationValues(8650, 8700, new DateOnly(2020, 1, 1), new DateOnly(2019, 12, 31))),
                "WellStrap:Perforations:ClosedBeforeOpened");
        });
    }

    [Theory]
    [InlineData("2019-12-31", false)]
    [InlineData("2020-01-01", true)]
    [InlineData("2023-06-30", true)]
    [InlineData("2023-07-01", false)]
    public async Task Perforation_is_open_from_its_opened_date_until_the_day_before_it_closed(string date, bool expected)
    {
        var tenant = await NewTenantAsync("dr-open-" + date.Replace("-", ""));
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var perforation = await Downhole.AddPerforationAsync(d.Well, d.CompletionId,
                new PerforationValues(8650, 8700, new DateOnly(2020, 1, 1), new DateOnly(2023, 7, 1)));
            perforation.IsOpenOn(DateOnly.Parse(date)).ShouldBe(expected);
        });
    }

    [Fact]
    public async Task Perforation_with_no_dates_counts_as_open()
    {
        var tenant = await NewTenantAsync("dr-nodates");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var perforation = await Downhole.AddPerforationAsync(d.Well, d.CompletionId, new PerforationValues(8650, 8700));
            perforation.IsOpenOn(new DateOnly(1990, 1, 1)).ShouldBeTrue();
            perforation.IsOpenOn(new DateOnly(2026, 1, 1)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Plug_removed_before_it_was_set_is_refused()
    {
        var tenant = await NewTenantAsync("dr-plug");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await ShouldRefuseAsync(
                () => Downhole.AddPlugAsync(d.Well, d.WellboreId,
                    new PlugValues(d.BridgePlug, 8600, SetDate: new DateOnly(2021, 5, 1), RemovedDate: new DateOnly(2021, 4, 1))),
                "WellStrap:Plugs:RemovedBeforeSet");
            await ShouldRefuseAsync(
                () => Downhole.AddPlugAsync(d.Well, d.WellboreId, new PlugValues(d.BridgePlug, 8600, 8500)),
                "WellStrap:Plugs:BottomAboveTop");

            var plug = await Downhole.AddPlugAsync(d.Well, d.WellboreId,
                new PlugValues(d.BridgePlug, 8600, SetDate: new DateOnly(2021, 5, 1), RemovedDate: new DateOnly(2022, 5, 1)));
            plug.IsInHoleOn(new DateOnly(2021, 5, 1)).ShouldBeTrue();
            plug.IsInHoleOn(new DateOnly(2022, 5, 1)).ShouldBeFalse();
            plug.IsInHoleOn(new DateOnly(2021, 4, 30)).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Plug_type_must_be_an_active_entry_of_the_plug_list()
    {
        var tenant = await NewTenantAsync("dr-plugtype");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await ShouldRefuseAsync(
                () => Downhole.AddPlugAsync(d.Well, d.WellboreId, new PlugValues(d.Basics.ForemanId, 8600)),
                "WellStrap:Detail:UnknownReference");

            var plug = await Downhole.AddPlugAsync(d.Well, d.WellboreId, new PlugValues(d.CementPlug, 8500, 8600));
            await GetRequiredService<IRepository<Plug, Guid>>().InsertAsync(plug, autoSave: true);
            await Lists.UpdatePlugTypeAsync(d.CementPlug, new SaveSimpleEntryDto { Name = "Cement plug", IsActive = false });

            await ShouldRefuseAsync(
                () => Downhole.AddPlugAsync(d.Well, d.WellboreId, new PlugValues(d.CementPlug, 100)),
                "WellStrap:Detail:InactiveReference");
            await Downhole.ChangePlugAsync(plug, new PlugValues(d.CementPlug, 8450, 8600));
            plug.Top.ShouldBe(8450);
        });
    }

    [Fact]
    public async Task One_formation_top_per_formation_per_wellbore()
    {
        var tenant = await NewTenantAsync("dr-formation");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var tops = GetRequiredService<IRepository<FormationTop, Guid>>();
            await tops.InsertAsync(await Downhole.AddFormationTopAsync(d.Well, d.WellboreId, d.FormationId, 4350, null), autoSave: true);

            await ShouldRefuseAsync(
                () => Downhole.AddFormationTopAsync(d.Well, d.WellboreId, d.FormationId, 4400, null), "WellStrap:Formations:Duplicate");
            await ShouldRefuseAsync(
                () => Downhole.AddFormationTopAsync(d.Well, d.WellboreId, Guid.NewGuid(), 4400, null), "WellStrap:Detail:UnknownReference");
        });
    }

    [Fact]
    public async Task Foreman_given_as_a_formation_is_refused()
    {
        var tenant = await NewTenantAsync("dr-kind");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await ShouldRefuseAsync(
                () => Downhole.AddFormationTopAsync(d.Well, d.WellboreId, d.Basics.ForemanId, 4350, null),
                "WellStrap:Detail:UnknownReference");
        });
    }

    [Fact]
    public async Task One_fluid_level_per_completion_date_and_kind()
    {
        var tenant = await NewTenantAsync("dr-fluid");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var levels = GetRequiredService<IRepository<FluidLevel, Guid>>();
            var day = new DateOnly(2026, 3, 4);
            await levels.InsertAsync(
                await Downhole.AddFluidLevelAsync(d.Well, d.CompletionId, new FluidLevelValues(day, 6200, FluidLevelKind.Producing)), autoSave: true);
            await levels.InsertAsync(
                await Downhole.AddFluidLevelAsync(d.Well, d.CompletionId, new FluidLevelValues(day, 4100, FluidLevelKind.Static)), autoSave: true);

            await ShouldRefuseAsync(
                () => Downhole.AddFluidLevelAsync(d.Well, d.CompletionId, new FluidLevelValues(day, 6300, FluidLevelKind.Producing)),
                "WellStrap:FluidLevels:Duplicate");
            await ShouldRefuseAsync(
                () => Downhole.AddFluidLevelAsync(d.Well, d.CompletionId,
                    new FluidLevelValues(DateOnly.FromDateTime(DateTime.Now.AddDays(2)), 6300, FluidLevelKind.Producing)),
                "WellStrap:Detail:FutureDate");
        });
    }

    [Fact]
    public async Task Records_must_belong_to_the_well_they_are_added_through()
    {
        var tenant = await NewTenantAsync("dr-owner");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            var (otherWell, otherCompletion) = await AddWellAsync(d.Basics, "2");
            var otherBore = otherWell.Wellbores.Single().Id;

            await ShouldRefuseAsync(
                () => Downhole.AddPerforationAsync(d.Well, otherCompletion.Id, new PerforationValues(100, 200)), "WellStrap:Detail:NotInThisWell");
            await ShouldRefuseAsync(
                () => Downhole.AddFluidLevelAsync(d.Well, otherCompletion.Id, new FluidLevelValues(new DateOnly(2026, 1, 1), 100, FluidLevelKind.Static)),
                "WellStrap:Detail:NotInThisWell");
            await ShouldRefuseAsync(
                () => Downhole.AddPlugAsync(d.Well, otherBore, new PlugValues(d.CementPlug, 100)), "WellStrap:Detail:NotInThisWell");
            await ShouldRefuseAsync(
                () => Downhole.AddFormationTopAsync(d.Well, otherBore, d.FormationId, 100, null), "WellStrap:Detail:NotInThisWell");
        });
    }

    [Fact]
    public async Task Plug_type_and_formation_in_use_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("dr-inuse");
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            await GetRequiredService<IRepository<Plug, Guid>>().InsertAsync(
                await Downhole.AddPlugAsync(d.Well, d.WellboreId, new PlugValues(d.CementPlug, 8500, 8600)), autoSave: true);
            await GetRequiredService<IRepository<FormationTop, Guid>>().InsertAsync(
                await Downhole.AddFormationTopAsync(d.Well, d.WellboreId, d.FormationId, 4350, 4900), autoSave: true);

            await ShouldRefuseAsync(() => Lists.DeletePlugTypeAsync(d.CementPlug), "WellStrap:Lists:InUse");
            await ShouldRefuseAsync(() => Lists.DeleteItemAsync(d.FormationId), "WellStrap:Lists:InUse");
            await Lists.DeletePlugTypeAsync(d.BridgePlug);
        });
    }
}
