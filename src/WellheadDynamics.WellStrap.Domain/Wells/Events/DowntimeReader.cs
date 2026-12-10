using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>Reads wells' down intervals from their events. Only reads: it is what allocation and reports count downtime from.</summary>
public class DowntimeReader : DomainService
{
    private readonly IRepository<WellEvent, Guid> _events;

    public DowntimeReader(IRepository<WellEvent, Guid> events)
    {
        _events = events;
    }

    /// <summary>
    /// Each well's intervals that cover any part of the days from <paramref name="from"/> through
    /// <paramref name="to"/>, in one read. A well with none is absent.
    /// </summary>
    public async Task<Dictionary<Guid, List<DownInterval>>> IntervalsAsync(IReadOnlyCollection<Guid> wellIds, DateOnly from, DateOnly to)
    {
        if (wellIds.Count == 0)
        {
            return new Dictionary<Guid, List<DownInterval>>();
        }

        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to >= DateOnly.MaxValue.AddDays(-1) ? DateTime.MaxValue : to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var query = (await _events.GetQueryableAsync())
            .Where(x => wellIds.Contains(x.WellId) && x.DownFrom != null && x.DownFrom < end && (x.BackOn == null || x.BackOn > start))
            .Select(x => new { x.WellId, x.DownFrom, x.BackOn });
        return (await AsyncExecuter.ToListAsync(query))
            .GroupBy(x => x.WellId)
            .ToDictionary(x => x.Key, x => x.Select(i => new DownInterval(i.DownFrom!.Value, i.BackOn)).OrderBy(i => i.From).ToList());
    }
}
