using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using WellheadDynamics.WellStrap.Operators;

namespace WellheadDynamics.WellStrap.Wells;

public class LeaseWellCounter : ILeaseWellCounter, ITransientDependency
{
    private readonly IRepository<Well, Guid> _wells;
    private readonly IAsyncQueryableExecuter _executer;

    public LeaseWellCounter(IRepository<Well, Guid> wells, IAsyncQueryableExecuter executer)
    {
        _wells = wells;
        _executer = executer;
    }

    public async Task<Dictionary<Guid, int>> CountAsync(IEnumerable<Guid> leaseIds, IReadOnlyCollection<Guid>? onlyWellIds = null)
    {
        var ids = leaseIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var query = (await _wells.GetQueryableAsync())
            .Where(x => ids.Contains(x.LeaseId) && (onlyWellIds == null || onlyWellIds.Contains(x.Id)))
            .GroupBy(x => x.LeaseId)
            .Select(g => new { LeaseId = g.Key, Count = g.Count() });
        return (await _executer.ToListAsync(query)).ToDictionary(x => x.LeaseId, x => x.Count);
    }
}
