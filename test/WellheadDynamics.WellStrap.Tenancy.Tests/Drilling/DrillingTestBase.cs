using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using WellheadDynamics.WellStrap.Drilling;
using WellheadDynamics.WellStrap.Tenancy.JobCosts;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Tenancy.Drilling;

/// <summary>A well with a drilling job of three days, March 2 to 4, 2026, and nothing on them yet.</summary>
public abstract class DrillingTestBase : JobCostTestBase
{
    protected IDrillingAppService Drilling => GetRequiredService<IDrillingAppService>();
    protected IDrillingOperationsAppService Operations => GetRequiredService<IDrillingOperationsAppService>();

    protected record Rig(Basics B, Well Well, Guid EventId, Guid[] Days);

    protected static DateOnly March(int day) => new(2026, 3, day);

    protected async Task<Guid> DrillingEventAsync(Well well, params int[] marchDays)
    {
        var e = await EventService.CreateAsync(well.Id, new SaveWellEventDto
        {
            Category = WellEventCategory.Drilling, Summary = "Drill new well", Contractor = "Llano Drilling",
            Drilling = new SaveDrillingJobDto { WellboreId = well.Wellbores.First().Id, Rig = "Rig 14", Supervisor = "R. Castellanos", ProposedDepth = 8400 }
        });
        foreach (var day in marchDays)
        {
            await EventService.AddDayAsync(e.Id, new SaveWellEventDayDto { WorkDate = March(day) });
        }

        return e.Id;
    }

    protected async Task<Rig> SeedJobAsync()
    {
        var b = await SeedBasicsAsync();
        var well = (await AddWellAsync(b, "9")).well;
        var eventId = await DrillingEventAsync(well, 2, 3, 4);
        var days = (await EventService.GetAsync(eventId)).Days.Select(x => x.Id).ToArray();
        return new Rig(b, well, eventId, days);
    }

    protected async Task<Guid> OpAsync(string name) => (await Operations.GetListAsync()).Items.Single(x => x.Name == name).Id;

    protected async Task<SaveTimeLineDto> LineAsync(string to, string operation = "Drilling", string? description = null, decimal? depth = null) =>
        new() { To = TimeOnly.Parse(to), OperationId = await OpAsync(operation), Description = description, Depth = depth };

    protected static SaveBitDto Bit(int number, decimal? depthIn = null, decimal? depthOut = null, decimal? size = 7.875m) =>
        new() { Number = number, Size = size, Make = "Caprock Bits", Type = "PDC", SerialNumber = $"SN-{number}", DepthIn = depthIn, DepthOut = depthOut };

    protected static async Task RefusedAsync(string code, Func<Task> action) =>
        (await Should.ThrowAsync<BusinessException>(action)).Code.ShouldBe($"WellStrap:Drilling:{code}");
}
