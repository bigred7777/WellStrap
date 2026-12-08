using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Data;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Lists;

public class DetailListsTests : WellsTestBase
{
    private IListsAppService Lists => GetRequiredService<IListsAppService>();

    [Fact]
    public async Task New_tenant_starts_with_the_default_string_component_plug_and_cement_lists()
    {
        var tenant = await NewTenantAsync("dl-defaults");
        await InTenantAsync(tenant, async () =>
        {
            var strings = (await Lists.GetStringTypesAsync()).Items;
            strings.Select(x => x.Code).ShouldBe(new[] { "COND", "SURF", "INT", "PROD", "LINER", "TBG", "RODS" });
            strings.Single(x => x.Code == "LINER").Kind.ShouldBe(StringKind.Liner);
            strings.Count(x => x.Kind == StringKind.Casing).ShouldBe(4);

            var components = (await Lists.GetComponentTypesAsync()).Items;
            components.Count(x => x.Kind == StringKind.Casing).ShouldBe(9);
            components.Count(x => x.Kind == StringKind.Tubing).ShouldBe(16);
            components.Count(x => x.Kind == StringKind.Rods).ShouldBe(11);
            components.Where(x => x.IsMainPipe).Select(x => x.Name).ShouldBe(new[] { "Casing", "Tubing", "Rods" });

            (await Lists.GetPlugTypesAsync()).Items.Count.ShouldBe(10);
            (await Lists.GetCementTopMethodsAsync()).Items.Select(x => x.Name).ShouldBe(new[]
            {
                "Circulated", "Calculated", "Cement bond log", "Temperature survey", "Estimated"
            });
        });
    }

    [Fact]
    public async Task Seeding_twice_does_not_duplicate_them()
    {
        var tenant = await NewTenantAsync("dl-reseed");
        await GetRequiredService<IDataSeeder>().SeedAsync(new DataSeedContext(tenant));
        await InTenantAsync(tenant, async () =>
        {
            (await Lists.GetStringTypesAsync(true)).Items.Count.ShouldBe(7);
            (await Lists.GetComponentTypesAsync(null, true)).Items.Count.ShouldBe(36);
            (await Lists.GetPlugTypesAsync(true)).Items.Count.ShouldBe(10);
            (await Lists.GetCementTopMethodsAsync(true)).Items.Count.ShouldBe(5);
        });
    }

    [Fact]
    public async Task Component_type_names_repeat_across_kinds_but_not_within_one()
    {
        var tenant = await NewTenantAsync("dl-names");
        await InTenantAsync(tenant, async () =>
        {
            await Lists.CreateComponentTypeAsync(new SaveComponentTypeDto { Name = "Centralizer", Kind = StringKind.Casing });
            await Lists.CreateComponentTypeAsync(new SaveComponentTypeDto { Name = "Centralizer", Kind = StringKind.Tubing });
            (await Should.ThrowAsync<BusinessException>(() =>
                    Lists.CreateComponentTypeAsync(new SaveComponentTypeDto { Name = "centralizer", Kind = StringKind.Casing })))
                .Code.ShouldBe("WellStrap:Lists:DuplicateName");
        });
    }

    [Fact]
    public async Task Component_type_of_kind_liner_is_refused()
    {
        var tenant = await NewTenantAsync("dl-liner");
        await InTenantAsync(tenant, async () =>
        {
            (await Should.ThrowAsync<BusinessException>(() =>
                    Lists.CreateComponentTypeAsync(new SaveComponentTypeDto { Name = "Liner top packer", Kind = StringKind.Liner })))
                .Code.ShouldBe("WellStrap:Lists:KindNotAllowed");
        });
    }

    [Fact]
    public async Task Component_types_can_be_read_for_one_kind()
    {
        var tenant = await NewTenantAsync("dl-kind");
        await InTenantAsync(tenant, async () =>
        {
            (await Lists.GetComponentTypesAsync(StringKind.Rods)).Items.Count.ShouldBe(11);
            // A liner string is built from the casing types.
            (await Lists.GetComponentTypesAsync(StringKind.Liner)).Items.All(x => x.Kind == StringKind.Casing).ShouldBeTrue();
            (await Lists.GetComponentTypesAsync(StringKind.Liner)).Items.Count.ShouldBe(9);
        });
    }

    [Fact]
    public async Task Formation_is_a_name_only_list()
    {
        var tenant = await NewTenantAsync("dl-formation");
        await InTenantAsync(tenant, async () =>
        {
            await Lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Formation, Name = "San Andres" });
            (await Lists.GetItemsAsync(ListKind.Formation)).Items.Single().Name.ShouldBe("San Andres");
            (await Lists.GetItemsAsync(ListKind.Field)).Items.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task These_lists_are_separate_per_tenant()
    {
        var a = await NewTenantAsync("dl-iso-a");
        var b = await NewTenantAsync("dl-iso-b");
        await InTenantAsync(a, () => Lists.CreatePlugTypeAsync(new SavePlugTypeDto { Name = "Only in A" }));
        await InTenantAsync(b, async () =>
        {
            (await Lists.GetPlugTypesAsync(true)).Items.Select(x => x.Name).ShouldNotContain("Only in A");
            (await Should.ThrowAsync<BusinessException>(() => Lists.CreatePlugTypeAsync(new SavePlugTypeDto { Name = "junk" })))
                .Code.ShouldBe("WellStrap:Lists:DuplicateName");
        });
    }

    [Fact]
    public async Task A_new_tenant_gets_symbols_on_its_default_component_and_plug_types()
    {
        var tenant = await NewTenantAsync("dl-symbols");
        await InTenantAsync(tenant, async () =>
        {
            var components = (await Lists.GetComponentTypesAsync()).Items.ToDictionary(x => (x.Kind, x.Name), x => x.Symbol);
            components[(StringKind.Casing, "Casing")].ShouldBe(ComponentSymbol.Pipe);
            components[(StringKind.Casing, "Float shoe")].ShouldBe(ComponentSymbol.Shoe);
            components[(StringKind.Casing, "Liner hanger")].ShouldBe(ComponentSymbol.Hanger);
            components[(StringKind.Casing, "Crossover")].ShouldBe(ComponentSymbol.Crossover);
            components[(StringKind.Casing, "Other")].ShouldBe(ComponentSymbol.Generic);
            components[(StringKind.Tubing, "Packer")].ShouldBe(ComponentSymbol.Packer);
            components[(StringKind.Tubing, "Tubing anchor")].ShouldBe(ComponentSymbol.Anchor);
            components[(StringKind.Tubing, "Seating nipple")].ShouldBe(ComponentSymbol.Nipple);
            components[(StringKind.Tubing, "ESP pump")].ShouldBe(ComponentSymbol.EspPump);
            components[(StringKind.Tubing, "ESP motor")].ShouldBe(ComponentSymbol.EspMotor);
            components[(StringKind.Tubing, "ESP gas separator")].ShouldBe(ComponentSymbol.GasSeparator);
            components[(StringKind.Rods, "Insert pump")].ShouldBe(ComponentSymbol.Pump);
            components[(StringKind.Rods, "Sinker bars")].ShouldBe(ComponentSymbol.SinkerBar);
            components[(StringKind.Rods, "Polished rod")].ShouldBe(ComponentSymbol.PolishedRod);
            components.Where(x => x.Value == ComponentSymbol.Pipe).Select(x => x.Key.Name).OrderBy(x => x)
                .ShouldBe(new[] { "Casing", "Mud anchor", "Pony rods", "Rods", "Tubing" });

            var plugs = (await Lists.GetPlugTypesAsync()).Items.ToDictionary(x => x.Name, x => x.Symbol);
            plugs["Cement plug"].ShouldBe(PlugSymbol.CementPlug);
            plugs["Cast iron bridge plug"].ShouldBe(PlugSymbol.BridgePlug);
            plugs["Retrievable bridge plug"].ShouldBe(PlugSymbol.BridgePlug);
            plugs["Cement retainer"].ShouldBe(PlugSymbol.Retainer);
            plugs["Packer"].ShouldBe(PlugSymbol.Packer);
            plugs["Fish"].ShouldBe(PlugSymbol.Fish);
            plugs["Junk"].ShouldBe(PlugSymbol.Fish);
            plugs["Fill"].ShouldBe(PlugSymbol.Fill);
            plugs["Sand"].ShouldBe(PlugSymbol.Fill);
            plugs["Other"].ShouldBe(PlugSymbol.Generic);
        });
    }

    [Fact]
    public async Task Seeding_again_sets_symbols_only_where_the_entry_is_still_generic_and_default_named()
    {
        var tenant = await NewTenantAsync("dl-resymbol");
        await InTenantAsync(tenant, async () =>
        {
            var components = (await Lists.GetComponentTypesAsync()).Items;
            async Task SetAsync(string name, StringKind kind, ComponentSymbol symbol, string? newName = null)
            {
                var x = components.Single(c => c.Kind == kind && c.Name == name);
                await Lists.UpdateComponentTypeAsync(x.Id, new SaveComponentTypeDto
                {
                    Name = newName ?? name, Kind = kind, IsMainPipe = x.IsMainPipe, Symbol = symbol, SortOrder = x.SortOrder
                });
            }

            // As a tenant from before the schematic would have it, a deliberate choice, and a renamed entry.
            await SetAsync("Packer", StringKind.Tubing, ComponentSymbol.Generic);
            await SetAsync("Float shoe", StringKind.Casing, ComponentSymbol.Collar);
            await SetAsync("Insert pump", StringKind.Rods, ComponentSymbol.Generic, "Rod pump");

            var fish = (await Lists.GetPlugTypesAsync()).Items.Single(x => x.Name == "Fish");
            await Lists.UpdatePlugTypeAsync(fish.Id, new SavePlugTypeDto { Name = "Fish", Symbol = PlugSymbol.Generic, SortOrder = fish.SortOrder });
        });

        await GetRequiredService<IDataSeeder>().SeedAsync(new DataSeedContext(tenant));

        await InTenantAsync(tenant, async () =>
        {
            var components = (await Lists.GetComponentTypesAsync()).Items;
            components.Single(x => x.Kind == StringKind.Tubing && x.Name == "Packer").Symbol.ShouldBe(ComponentSymbol.Packer);
            components.Single(x => x.Name == "Float shoe").Symbol.ShouldBe(ComponentSymbol.Collar);
            components.Single(x => x.Name == "Rod pump").Symbol.ShouldBe(ComponentSymbol.Generic);
            (await Lists.GetPlugTypesAsync()).Items.Single(x => x.Name == "Fish").Symbol.ShouldBe(PlugSymbol.Fish);
        });
    }

    [Fact]
    public async Task A_component_type_and_a_plug_type_save_and_return_their_symbol()
    {
        var tenant = await NewTenantAsync("dl-savesym");
        await InTenantAsync(tenant, async () =>
        {
            var component = await Lists.CreateComponentTypeAsync(new SaveComponentTypeDto
            {
                Name = "Hydraulic set packer", Kind = StringKind.Tubing, Symbol = ComponentSymbol.Packer
            });
            component.Symbol.ShouldBe(ComponentSymbol.Packer);
            (await Lists.CreateComponentTypeAsync(new SaveComponentTypeDto { Name = "Wiper plug", Kind = StringKind.Casing }))
                .Symbol.ShouldBe(ComponentSymbol.Generic);

            var plug = await Lists.CreatePlugTypeAsync(new SavePlugTypeDto { Name = "Composite plug", Symbol = PlugSymbol.BridgePlug });
            plug.Symbol.ShouldBe(PlugSymbol.BridgePlug);
            (await Lists.UpdatePlugTypeAsync(plug.Id, new SavePlugTypeDto { Name = "Composite plug", Symbol = PlugSymbol.Retainer }))
                .Symbol.ShouldBe(PlugSymbol.Retainer);
            (await Lists.GetPlugTypesAsync()).Items.Single(x => x.Id == plug.Id).Symbol.ShouldBe(PlugSymbol.Retainer);
        });
    }
}
