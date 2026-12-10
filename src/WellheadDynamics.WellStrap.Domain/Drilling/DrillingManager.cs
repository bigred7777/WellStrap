using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Drilling;

/// <summary>
/// Removes what hangs on a drilling job. Kept apart from <see cref="DrillingManager"/> so that the
/// event's own manager and the well's cleaner can use it without knowing how the records are kept.
/// </summary>
public class DrillingRecords : DomainService
{
    private readonly IRepository<DrillingDay, Guid> _days;
    private readonly IRepository<DrillingTimeLine, Guid> _lines;
    private readonly IRepository<DrillBit, Guid> _bits;
    private readonly IRepository<BitRun, Guid> _runs;
    private readonly IRepository<DrillingJob, Guid> _jobs;

    public DrillingRecords(
        IRepository<DrillingDay, Guid> days, IRepository<DrillingTimeLine, Guid> lines, IRepository<DrillBit, Guid> bits,
        IRepository<BitRun, Guid> runs, IRepository<DrillingJob, Guid> jobs)
    {
        _days = days;
        _lines = lines;
        _bits = bits;
        _runs = runs;
        _jobs = jobs;
    }

    /// <summary>Whether the event has a day's figures, a time-log line, a bit or a bit run.</summary>
    public async Task<bool> HasAsync(Guid wellEventId) =>
        await _days.AnyAsync(x => x.WellEventId == wellEventId) || await _lines.AnyAsync(x => x.WellEventId == wellEventId)
        || await _bits.AnyAsync(x => x.WellEventId == wellEventId) || await _runs.AnyAsync(x => x.WellEventId == wellEventId);

    /// <summary>The hours the day's time log covers; null when it has no line.</summary>
    public async Task<decimal?> LogHoursAsync(Guid wellEventDayId) =>
        DrillingRules.DayHours((await _lines.GetListAsync(x => x.WellEventDayId == wellEventDayId)).Select(x => x.EndMinutes));

    public async Task RemoveDayAsync(Guid wellEventDayId)
    {
        await _lines.DeleteAsync(x => x.WellEventDayId == wellEventDayId, autoSave: true);
        await _runs.DeleteAsync(x => x.WellEventDayId == wellEventDayId, autoSave: true);
        await _days.DeleteAsync(x => x.WellEventDayId == wellEventDayId, autoSave: true);
    }

    /// <summary>Everything of these events, their jobs included.</summary>
    public async Task RemoveEventsAsync(IReadOnlyCollection<Guid> wellEventIds)
    {
        await _lines.DeleteAsync(x => wellEventIds.Contains(x.WellEventId), autoSave: true);
        await _runs.DeleteAsync(x => wellEventIds.Contains(x.WellEventId), autoSave: true);
        await _days.DeleteAsync(x => wellEventIds.Contains(x.WellEventId), autoSave: true);
        await _bits.DeleteAsync(x => wellEventIds.Contains(x.WellEventId), autoSave: true);
        await _jobs.DeleteAsync(x => wellEventIds.Contains(x.WellEventId), autoSave: true);
    }

    public async Task RemoveWellAsync(Guid wellId)
    {
        await _lines.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _runs.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _days.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _bits.DeleteAsync(x => x.WellId == wellId, autoSave: true);
        await _jobs.DeleteAsync(x => x.WellId == wellId, autoSave: true);
    }

    /// <summary>The events that are the drilling of this wellbore.</summary>
    public async Task<List<Guid>> EventsOfWellboreAsync(Guid wellboreId) =>
        (await _jobs.GetListAsync(x => x.WellboreId == wellboreId)).Select(x => x.WellEventId).ToList();
}

/// <summary>
/// Keeps a drilling job's days, time logs and bits, with their rules. Every method takes the event,
/// which must be of the Drilling category; a day, line, bit or run that is not that event's is not found.
/// </summary>
public class DrillingManager : DomainService
{
    private readonly IRepository<WellEvent, Guid> _events;
    private readonly IRepository<DrillingDay, Guid> _days;
    private readonly IRepository<DrillingTimeLine, Guid> _lines;
    private readonly IRepository<DrillBit, Guid> _bits;
    private readonly IRepository<BitRun, Guid> _runs;
    private readonly IRepository<DrillingOperation, Guid> _operations;

    public DrillingManager(
        IRepository<WellEvent, Guid> events, IRepository<DrillingDay, Guid> days, IRepository<DrillingTimeLine, Guid> lines,
        IRepository<DrillBit, Guid> bits, IRepository<BitRun, Guid> runs, IRepository<DrillingOperation, Guid> operations)
    {
        _events = events;
        _days = days;
        _lines = lines;
        _bits = bits;
        _runs = runs;
        _operations = operations;
    }

    public static void CheckQuarterHour(TimeOnly time)
    {
        if (time.Minute % DrillingRules.Step != 0 || time.Second != 0 || time.Millisecond != 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.OffTheQuarterHour);
        }
    }

    public static void CheckIsJob(WellEvent job)
    {
        if (job.Category != WellEventCategory.Drilling)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.NotADrillingEvent);
        }
    }

    private static WellEventDay DayOf(WellEvent job, Guid dayId)
    {
        CheckIsJob(job);
        return job.Days.FirstOrDefault(x => x.Id == dayId) ?? throw new EntityNotFoundException(typeof(WellEventDay), dayId);
    }

    /// <summary>The day's drilling figures, made with the usual start time if the day has none yet.</summary>
    private async Task<DrillingDay> FiguresAsync(WellEvent job, Guid dayId)
    {
        var day = await _days.FirstOrDefaultAsync(x => x.WellEventDayId == dayId);
        return day ?? await _days.InsertAsync(new DrillingDay(GuidGenerator.Create(), job.WellId, job.Id, dayId, CurrentTenant.Id), autoSave: true);
    }

    /// <summary>
    /// Sets the day's figures. Moving the start keeps every line of the time log at its clock time, and
    /// is refused when a line would then end before the day starts or more than a day after it.
    /// </summary>
    public async Task<DrillingDay> SetDayAsync(WellEvent job, Guid dayId, DrillingDayValues values)
    {
        DayOf(job, dayId);
        DrillingDay.CheckValues(values);
        var day = await FiguresAsync(job, dayId);
        if (values.StartTime != day.StartTime)
        {
            var lines = await _lines.GetListAsync(x => x.WellEventDayId == dayId);
            if (!DrillingRules.StartChangeFits(day.StartTime, values.StartTime, lines.Select(x => x.EndMinutes)))
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Drilling.PastTheDay);
            }

            var shift = DrillingRules.Shift(day.StartTime, values.StartTime);
            foreach (var line in lines)
            {
                line.EndMinutes -= shift;
            }

            await _lines.UpdateManyAsync(lines, autoSave: true);
            day.Set(values);
            await _days.UpdateAsync(day, autoSave: true);
            await WriteHoursAsync(job, dayId);
            return day;
        }

        day.Set(values);
        await _days.UpdateAsync(day, autoSave: true);
        return day;
    }

    public async Task<DrillingTimeLine> SetLineAsync(WellEvent job, Guid dayId, Guid? lineId, TimeLineValues values)
    {
        DayOf(job, dayId);
        CheckQuarterHour(values.To);
        DrillingCheck.Figure(values.Depth, "Depth", DrillingConsts.MaxDepth, 1);
        DrillingCheck.Text(values.Description, DrillingConsts.MaxDescriptionLength);
        var lines = await _lines.GetListAsync(x => x.WellEventDayId == dayId);
        var line = lineId == null ? null : lines.FirstOrDefault(x => x.Id == lineId) ?? throw new EntityNotFoundException(typeof(DrillingTimeLine), lineId);

        var operation = await _operations.FindAsync(values.OperationId);
        if (operation == null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.UnknownOperation);
        }

        // An operation made inactive stays on the lines that have it, and cannot be put on another.
        if (!operation.IsActive && line?.DrillingOperationId != operation.Id)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.InactiveOperation);
        }

        var figures = await FiguresAsync(job, dayId);
        var end = DrillingRules.EndMinutes(figures.StartTime, values.To);
        if (lines.Any(x => x.EndMinutes == end && x.Id != lineId))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.SameEndTime);
        }

        if (line == null)
        {
            line = new DrillingTimeLine(GuidGenerator.Create(), job.WellId, job.Id, dayId, CurrentTenant.Id);
            line.Set(end, operation.Id, values.Description, values.Depth);
            await _lines.InsertAsync(line, autoSave: true);
        }
        else
        {
            line.Set(end, operation.Id, values.Description, values.Depth);
            await _lines.UpdateAsync(line, autoSave: true);
        }

        await WriteHoursAsync(job, dayId);
        return line;
    }

    /// <summary>Removes a line and returns the day it was on.</summary>
    public async Task<Guid> RemoveLineAsync(WellEvent job, Guid lineId)
    {
        CheckIsJob(job);
        var line = await _lines.FirstOrDefaultAsync(x => x.Id == lineId && x.WellEventId == job.Id) ?? throw new EntityNotFoundException(typeof(DrillingTimeLine), lineId);
        await _lines.DeleteAsync(line, autoSave: true);
        await WriteHoursAsync(job, line.WellEventDayId);
        return line.WellEventDayId;
    }

    /// <summary>The day a line of this job is on.</summary>
    public async Task<Guid> DayOfLineAsync(WellEvent job, Guid lineId)
    {
        CheckIsJob(job);
        var line = await _lines.FirstOrDefaultAsync(x => x.Id == lineId && x.WellEventId == job.Id) ?? throw new EntityNotFoundException(typeof(DrillingTimeLine), lineId);
        return line.WellEventDayId;
    }

    /// <summary>The event day's hours follow its time log once the log has a line. An emptied log leaves them as they were.</summary>
    private async Task WriteHoursAsync(WellEvent job, Guid dayId)
    {
        var hours = DrillingRules.DayHours((await _lines.GetListAsync(x => x.WellEventDayId == dayId)).Select(x => x.EndMinutes));
        var day = job.Days.First(x => x.Id == dayId);
        if (hours != null && day.Hours != hours)
        {
            job.SetDay(day.Id, day.Id, day.WorkDate, hours, day.Narrative);
            await _events.UpdateAsync(job, autoSave: true);
        }
    }

    public async Task<DrillBit> SetBitAsync(WellEvent job, Guid? bitId, BitValues values)
    {
        CheckIsJob(job);
        DrillBit.CheckValues(values);
        var bits = await _bits.GetListAsync(x => x.WellEventId == job.Id);
        var bit = bitId == null ? null : bits.FirstOrDefault(x => x.Id == bitId) ?? throw new EntityNotFoundException(typeof(DrillBit), bitId);
        if (bits.Any(x => x.Number == values.Number && x.Id != bitId))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.DuplicateBitNumber).WithData("Number", values.Number);
        }

        if (bit == null)
        {
            bit = new DrillBit(GuidGenerator.Create(), job.WellId, job.Id, CurrentTenant.Id);
            bit.Set(values);
            return await _bits.InsertAsync(bit, autoSave: true);
        }

        bit.Set(values);
        return await _bits.UpdateAsync(bit, autoSave: true);
    }

    public async Task RemoveBitAsync(WellEvent job, Guid bitId)
    {
        CheckIsJob(job);
        var bit = await _bits.FirstOrDefaultAsync(x => x.Id == bitId && x.WellEventId == job.Id) ?? throw new EntityNotFoundException(typeof(DrillBit), bitId);
        await _runs.DeleteAsync(x => x.DrillBitId == bitId, autoSave: true);
        await _bits.DeleteAsync(bit, autoSave: true);
    }

    public async Task<BitRun> SetRunAsync(WellEvent job, Guid dayId, Guid? runId, BitRunValues values)
    {
        DayOf(job, dayId);
        BitRun.CheckValues(values);
        var run = runId == null ? null
            : await _runs.FirstOrDefaultAsync(x => x.Id == runId && x.WellEventId == job.Id) ?? throw new EntityNotFoundException(typeof(BitRun), runId);
        if (!await _bits.AnyAsync(x => x.Id == values.BitId && x.WellEventId == job.Id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.UnknownBit);
        }

        if (await _runs.AnyAsync(x => x.WellEventDayId == dayId && x.DrillBitId == values.BitId && x.Id != runId))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.BitAlreadyRanThatDay);
        }

        if (run == null)
        {
            run = new BitRun(GuidGenerator.Create(), job.WellId, job.Id, dayId, CurrentTenant.Id);
            run.Set(values);
            return await _runs.InsertAsync(run, autoSave: true);
        }

        run.Set(values);
        return await _runs.UpdateAsync(run, autoSave: true);
    }

    /// <summary>The run of this job, or not found.</summary>
    public async Task<BitRun> RunAsync(WellEvent job, Guid runId)
    {
        CheckIsJob(job);
        return await _runs.FirstOrDefaultAsync(x => x.Id == runId && x.WellEventId == job.Id) ?? throw new EntityNotFoundException(typeof(BitRun), runId);
    }

    public async Task<Guid> RemoveRunAsync(WellEvent job, Guid runId)
    {
        var run = await RunAsync(job, runId);
        await _runs.DeleteAsync(run, autoSave: true);
        return run.WellEventDayId;
    }
}
