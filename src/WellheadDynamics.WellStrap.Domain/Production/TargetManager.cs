using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Production;

/// <summary>Saves and removes targets, keeping a completion's targets from overlapping.</summary>
public class TargetManager : DomainService
{
    private readonly IRepository<ProductionTarget, Guid> _targets;

    public TargetManager(IRepository<ProductionTarget, Guid> targets)
    {
        _targets = targets;
    }

    /// <summary>
    /// Adds a target. An earlier target that runs into it is ended the day before it starts: that is how
    /// "5.5 a day from September" becomes "until the new figure in January". One starting on or after
    /// its own start that it would reach is in the way, and is not touched: the new target is refused.
    /// </summary>
    public async Task<ProductionTarget> AddAsync(Completion completion, TargetValues values)
    {
        ProductionTarget.Check(values);
        var others = await _targets.GetListAsync(x => x.CompletionId == completion.Id);
        CheckLater(values, others);

        foreach (var earlier in others.Where(x => x.From < values.From && (x.To == null || x.To >= values.From)))
        {
            earlier.EndBefore(values.From);
            await _targets.UpdateAsync(earlier, autoSave: true);
        }

        return await _targets.InsertAsync(new ProductionTarget(GuidGenerator.Create(), completion.WellId, completion.Id, values, CurrentTenant.Id), autoSave: true);
    }

    /// <summary>Changes a target. An edit never cuts a neighbour short: it fits between them or is refused, and a refused edit changes nothing.</summary>
    public async Task UpdateAsync(ProductionTarget target, TargetValues values)
    {
        ProductionTarget.Check(values);
        var others = await _targets.GetListAsync(x => x.CompletionId == target.CompletionId && x.Id != target.Id);
        CheckLater(values, others);
        var earlier = others.Where(x => x.From < values.From && (x.To == null || x.To >= values.From)).OrderBy(x => x.From).FirstOrDefault();
        if (earlier != null)
        {
            throw InTheWay(earlier);
        }

        target.Set(values);
        await _targets.UpdateAsync(target, autoSave: true);
    }

    public Task DeleteAsync(ProductionTarget target) => _targets.DeleteAsync(target, autoSave: true);

    private static void CheckLater(TargetValues values, List<ProductionTarget> others)
    {
        if (others.Any(x => x.From == values.From))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Targets.SameStart).WithData("From", Long(values.From));
        }

        var later = others.Where(x => x.From > values.From && (values.To == null || x.From <= values.To)).OrderBy(x => x.From).FirstOrDefault();
        if (later != null)
        {
            throw InTheWay(later);
        }
    }

    private static BusinessException InTheWay(ProductionTarget other) =>
        new BusinessException(WellStrapDomainErrorCodes.Targets.Overlaps)
            .WithData("From", Long(other.From)).WithData("To", other.To == null ? "until changed" : Long(other.To.Value));

    private static string Long(DateOnly date) => date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
}
