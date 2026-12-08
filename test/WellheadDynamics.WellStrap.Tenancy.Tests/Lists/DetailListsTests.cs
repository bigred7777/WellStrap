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
        await InTenantAsync(a, () => Lists.CreatePlugTypeAsync(new SaveSimpleEntryDto { Name = "Only in A" }));
        await InTenantAsync(b, async () =>
        {
            (await Lists.GetPlugTypesAsync(true)).Items.Select(x => x.Name).ShouldNotContain("Only in A");
            (await Should.ThrowAsync<BusinessException>(() => Lists.CreatePlugTypeAsync(new SaveSimpleEntryDto { Name = "junk" })))
                .Code.ShouldBe("WellStrap:Lists:DuplicateName");
        });
    }
}
