using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>Finds the completions an entry screen is about, and names them the way people know them.</summary>
public class EntryCompletions : ITransientDependency
{
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<CompletionAssignment, Guid> _assignments;
    private readonly IRepository<CompletionClass, Guid> _classes;
    private readonly IRepository<CompletionStatus, Guid> _statuses;
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;

    public EntryCompletions(
        IRepository<Completion, Guid> completions,
        IRepository<CompletionAssignment, Guid> assignments,
        IRepository<CompletionClass, Guid> classes,
        IRepository<CompletionStatus, Guid> statuses,
        IRepository<Well, Guid> wells,
        IRepository<Lease, Guid> leases)
    {
        _completions = completions;
        _assignments = assignments;
        _classes = classes;
        _statuses = statuses;
        _wells = wells;
        _leases = leases;
    }

    public Task<List<Completion>> OfWellAsync(Guid wellId) => _completions.GetListAsync(x => x.WellId == wellId, includeDetails: true);

    public Task<List<Completion>> ByIdsAsync(IReadOnlyCollection<Guid> ids) =>
        _completions.GetListAsync(x => ids.Contains(x.Id), includeDetails: true);

    /// <summary>The ids of the classes that produce, or that inject.</summary>
    public async Task<HashSet<Guid>> ClassIdsAsync(bool injection) =>
        (await _classes.GetListAsync(x => injection ? x.IsInjection : x.IsProducing)).Select(x => x.Id).ToHashSet();

    /// <summary>
    /// Tells whether a completion, as it was assigned on some date, is waiting for an entry: active, and
    /// of a class that produces (for tests) or injects (for readings). A well that is shut in or plugged
    /// is not, though an entry made for it anyway still shows.
    /// </summary>
    public async Task<Func<CompletionAssignment?, bool>> WaitingAsync(bool injection)
    {
        var classIds = await ClassIdsAsync(injection);
        var active = (await _statuses.GetListAsync(x => x.IsProducing)).Select(x => x.Id).ToHashSet();
        return x => x?.ClassId != null && classIds.Contains(x.ClassId.Value) && active.Contains(x.StatusId);
    }

    /// <summary>Completions that have ever flowed to the battery. The caller decides which of them did on its date.</summary>
    public async Task<List<Completion>> EverOnBatteryAsync(Guid batteryId)
    {
        var ids = (await _assignments.GetListAsync(x => x.BatteryId == batteryId)).Select(x => x.CompletionId).Distinct().ToList();
        return await ByIdsAsync(ids);
    }

    /// <summary>Completions that have ever had one of the classes.</summary>
    public async Task<List<Completion>> EverOfClassAsync(IReadOnlyCollection<Guid> classIds)
    {
        var ids = (await _assignments.GetListAsync(x => x.ClassId != null && classIds.Contains(x.ClassId.Value)))
            .Select(x => x.CompletionId).Distinct().ToList();
        return await ByIdsAsync(ids);
    }

    /// <summary>
    /// A name for each completion, written as wells are everywhere else ("Lease # 12"), with the completion's own number or name
    /// when its well has more than one.
    /// </summary>
    public async Task<Dictionary<Guid, string>> NamesAsync(IReadOnlyCollection<Completion> completions)
    {
        var wellIds = completions.Select(x => x.WellId).Distinct().ToList();
        var wells = (await _wells.GetListAsync(x => wellIds.Contains(x.Id))).ToDictionary(x => x.Id);
        var leaseIds = wells.Values.Select(x => x.LeaseId).Distinct().ToList();
        var leases = (await _leases.GetListAsync(x => leaseIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);
        var perWell = (await _completions.GetListAsync(x => wellIds.Contains(x.WellId))).ToLookup(x => x.WellId);
        return completions.ToDictionary(x => x.Id, x =>
        {
            var name = wells.TryGetValue(x.WellId, out var well) ? $"{leases.GetValueOrDefault(well.LeaseId)} # {well.WellNumber}".Trim() : "";
            return perWell[x.WellId].Count() > 1 ? $"{name} · {(x.Name.IsNullOrWhiteSpace() ? $"completion {x.Number}" : x.Name)}" : name;
        });
    }
}
