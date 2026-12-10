using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Drilling;

/// <summary>One day of a drilling job with everything worked out for it.</summary>
public record DrillingDayData(
    WellEventDay Day, DrillingDay? Figures, int Number, int DaysFromSpud, decimal? Made,
    IReadOnlyList<DrillingTimeLine> Lines, IReadOnlyList<decimal> LineHours, IReadOnlyList<BitRun> Runs)
{
    public TimeOnly StartTime => Figures?.StartTime ?? DrillingDay.DefaultStart;
    public decimal? LogHours => DrillingRules.DayHours(Lines.Select(x => x.EndMinutes));
}

/// <summary>A drilling job read whole: its days in date order and its bits in number order.</summary>
public record DrillingJobData(
    WellEvent Event, DrillingJob Job, Wellbore? Wellbore, IReadOnlyList<DrillingDayData> Days, IReadOnlyList<DrillBit> Bits,
    IReadOnlyList<DrillingOperation> Operations)
{
    public IEnumerable<BitRun> RunsOf(Guid bitId) => Days.SelectMany(x => x.Runs).Where(x => x.DrillBitId == bitId);

    public BitTotals TotalsOf(DrillBit bit) => DrillingRules.Bit(RunsOf(bit.Id).Select(x => (x.Hours, x.Feet)));

    /// <summary>A bit's hours and feet through a day, counting earlier days by date.</summary>
    public BitTotals ToDate(Guid bitId, DrillingDayData through) =>
        DrillingRules.Bit(Days.Where(x => x.Day.WorkDate <= through.Day.WorkDate).SelectMany(x => x.Runs).Where(x => x.DrillBitId == bitId).Select(x => (x.Hours, x.Feet)));

    public string OperationName(Guid id) => Operations.FirstOrDefault(x => x.Id == id)?.Name ?? "";
}

/// <summary>
/// Reads drilling jobs for the pages and the reports, working every figure out through
/// <see cref="DrillingRules"/>. It checks no permission and no access: its callers do.
/// </summary>
public class DrillingReader : DomainService
{
    private readonly IRepository<WellEvent, Guid> _events;
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<DrillingJob, Guid> _jobs;
    private readonly IRepository<DrillingDay, Guid> _days;
    private readonly IRepository<DrillingTimeLine, Guid> _lines;
    private readonly IRepository<DrillBit, Guid> _bits;
    private readonly IRepository<BitRun, Guid> _runs;
    private readonly IRepository<DrillingOperation, Guid> _operations;

    public DrillingReader(
        IRepository<WellEvent, Guid> events, IRepository<Well, Guid> wells, IRepository<DrillingJob, Guid> jobs, IRepository<DrillingDay, Guid> days,
        IRepository<DrillingTimeLine, Guid> lines, IRepository<DrillBit, Guid> bits, IRepository<BitRun, Guid> runs, IRepository<DrillingOperation, Guid> operations)
    {
        _events = events;
        _wells = wells;
        _jobs = jobs;
        _days = days;
        _lines = lines;
        _bits = bits;
        _runs = runs;
        _operations = operations;
    }

    public async Task<DrillingJobData> OfEventAsync(WellEvent job) => (await BuildAsync(new[] { job })).Single();

    /// <summary>The drilling jobs of these wells that have a day from <paramref name="from"/> through <paramref name="to"/>, oldest first.</summary>
    public async Task<List<DrillingJobData>> OfWellsAsync(IReadOnlyCollection<Guid> wellIds, DateOnly from, DateOnly to)
    {
        var events = await _events.GetListAsync(x => x.Category == WellEventCategory.Drilling && wellIds.Contains(x.WellId), includeDetails: true);
        return await BuildAsync(events.Where(x => x.Days.Any(d => d.WorkDate >= from && d.WorkDate <= to)).ToList());
    }

    private async Task<List<DrillingJobData>> BuildAsync(IReadOnlyCollection<WellEvent> events)
    {
        var ids = events.Select(x => x.Id).ToList();
        var jobs = (await _jobs.GetListAsync(x => ids.Contains(x.WellEventId))).ToDictionary(x => x.WellEventId);
        var figures = (await _days.GetListAsync(x => ids.Contains(x.WellEventId))).ToDictionary(x => x.WellEventDayId);
        var lines = (await _lines.GetListAsync(x => ids.Contains(x.WellEventId))).ToLookup(x => x.WellEventDayId);
        var runs = (await _runs.GetListAsync(x => ids.Contains(x.WellEventId))).ToLookup(x => x.WellEventDayId);
        var bits = (await _bits.GetListAsync(x => ids.Contains(x.WellEventId))).ToLookup(x => x.WellEventId);
        var wellIds = events.Select(x => x.WellId).Distinct().ToList();
        var wells = (await _wells.GetListAsync(x => wellIds.Contains(x.Id), includeDetails: true)).ToDictionary(x => x.Id);
        var operations = await _operations.GetListAsync();

        var result = new List<DrillingJobData>();
        foreach (var e in events.Where(x => jobs.ContainsKey(x.Id)).OrderBy(x => x.Days.Select(d => (DateOnly?)d.WorkDate).Min() ?? x.Date).ThenBy(x => x.Id))
        {
            var job = jobs[e.Id];
            var bore = wells.GetValueOrDefault(e.WellId)?.Wellbores.FirstOrDefault(x => x.Id == job.WellboreId);
            var jobBits = bits[e.Id].OrderBy(x => x.Number).ToList();
            var ordered = e.Days.OrderBy(x => x.WorkDate).ToList();
            var made = DrillingRules.Made(ordered.Select(x => new DayDepth(x.WorkDate, figures.GetValueOrDefault(x.Id)?.Depth)).ToList(), jobBits.FirstOrDefault()?.DepthIn);
            var days = ordered.Select((day, i) =>
            {
                var dayLines = lines[day.Id].OrderBy(x => x.EndMinutes).ToList();
                return new DrillingDayData(
                    day, figures.GetValueOrDefault(day.Id), i + 1, DrillingRules.DaysFromSpud(day.WorkDate, bore?.SpudDate, ordered[0].WorkDate), made[i],
                    dayLines, DrillingRules.Hours(dayLines.Select(x => x.EndMinutes)), runs[day.Id].ToList());
            }).ToList();
            result.Add(new DrillingJobData(e, job, bore, days, jobBits, operations));
        }

        return result;
    }
}
