using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Tenancy;

/// <summary>Adds the lists and one well that tests of the downhole records start from.</summary>
public abstract class WellDetailTestBase : WellsTestBase
{
    protected record Detail(
        Basics Basics, Well Well, Guid WellboreId, Guid CompletionId,
        Guid Surface, Guid Production, Guid Liner, Guid Tubing, Guid Rods,
        Guid CasingPipe, Guid FloatShoe, Guid TubingPipe, Guid Packer, Guid RodsPipe,
        Guid CementPlug, Guid BridgePlug, Guid Circulated, Guid FormationId);

    protected StringManager Strings => GetRequiredService<StringManager>();
    protected IRepository<TubularString, Guid> StringRepository => GetRequiredService<IRepository<TubularString, Guid>>();

    protected async Task<Detail> SeedDetailAsync(string wellNumber = "1")
    {
        var lists = GetRequiredService<IListsAppService>();
        var basics = await SeedBasicsAsync();
        var (well, completion) = await AddWellAsync(basics, wellNumber);
        var strings = (await lists.GetStringTypesAsync()).Items;
        var components = (await lists.GetComponentTypesAsync()).Items;
        var plugs = (await lists.GetPlugTypesAsync()).Items;
        var methods = (await lists.GetCementTopMethodsAsync()).Items;
        var formation = await lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.Formation, Name = "San Andres" });

        Guid Component(StringKind kind, string name) => components.Single(x => x.Kind == kind && x.Name == name).Id;

        return new Detail(
            basics, well, well.Wellbores.Single().Id, completion.Id,
            strings.Single(x => x.Code == "SURF").Id,
            strings.Single(x => x.Code == "PROD").Id,
            strings.Single(x => x.Code == "LINER").Id,
            strings.Single(x => x.Code == "TBG").Id,
            strings.Single(x => x.Code == "RODS").Id,
            Component(StringKind.Casing, "Casing"),
            Component(StringKind.Casing, "Float shoe"),
            Component(StringKind.Tubing, "Tubing"),
            Component(StringKind.Tubing, "Packer"),
            Component(StringKind.Rods, "Rods"),
            plugs.Single(x => x.Name == "Cement plug").Id,
            plugs.Single(x => x.Name == "Cast iron bridge plug").Id,
            methods.Single(x => x.Name == "Circulated").Id,
            formation.Id);
    }

    /// <summary>Runs a string through the manager and saves it.</summary>
    protected async Task<TubularString> RunAsync(
        Detail d, Guid typeId, string runDate, bool onCompletion = false, decimal topDepth = 0,
        Guid? completionId = null, Guid? wellboreId = null, Guid? copyFrom = null)
    {
        var created = await Strings.RunAsync(
            d.Well, wellboreId ?? d.WellboreId, completionId ?? (onCompletion ? d.CompletionId : null), typeId,
            DateOnly.Parse(runDate), topDepth, copyFrom);
        await StringRepository.InsertAsync(created, autoSave: true);
        return created;
    }
}
