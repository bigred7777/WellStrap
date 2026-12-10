using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace WellheadDynamics.WellStrap.Production;

/// <summary>Reads targets for the screens and reports that set production against them.</summary>
public class TargetReader : DomainService
{
    private readonly IRepository<ProductionTarget, Guid> _targets;

    public TargetReader(IRepository<ProductionTarget, Guid> targets)
    {
        _targets = targets;
    }

    /// <summary>Every target of these completions, by completion.</summary>
    public async Task<ILookup<Guid, ProductionTarget>> OfCompletionsAsync(IReadOnlyCollection<Guid> completionIds)
    {
        var targets = completionIds.Count == 0
            ? new List<ProductionTarget>()
            : await _targets.GetListAsync(x => completionIds.Contains(x.CompletionId));
        return targets.ToLookup(x => x.CompletionId);
    }

    /// <summary>The figures of the target that covers the day, or null when none does.</summary>
    public static Volumes? Covering(IEnumerable<ProductionTarget> targets, DateOnly day) => targets.FirstOrDefault(x => x.Covers(day))?.Figures;
}
