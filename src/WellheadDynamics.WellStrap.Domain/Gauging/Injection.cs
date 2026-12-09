using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.MultiTenancy;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Gauging;

public record InjectionValues(
    decimal Reading, decimal Adjustment = 0, int? TubingPressure = null, int? CasingPressure = null, string? Comments = null);

/// <summary>The running total on a completion's injection meter for one product, read on a day.</summary>
public class InjectionReading : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid CompletionId { get; private set; }
    public InjectionProduct Product { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal Reading { get; internal set; }

    /// <summary>Added to the day's volume: a correction, or the make-good when a meter is replaced.</summary>
    public decimal Adjustment { get; internal set; }

    /// <summary>psi.</summary>
    public int? TubingPressure { get; internal set; }

    public int? CasingPressure { get; internal set; }
    public string? Comments { get; internal set; }

    protected InjectionReading()
    {
    }

    internal InjectionReading(Guid id, Guid completionId, InjectionProduct product, DateOnly date, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        CompletionId = completionId;
        Product = product;
        Date = date;
    }
}

/// <summary>
/// What went into a completion on a day, for one product. Never typed: <see cref="InjectionCalculator"/>
/// writes it from the readings, and rebuilding it from them gives the same rows.
/// </summary>
public class InjectionDailyVolume : BasicAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid CompletionId { get; private set; }
    public InjectionProduct Product { get; private set; }
    public DateOnly Date { get; private set; }

    /// <summary>Barrels for water and other, MCF for gas and CO2.</summary>
    public decimal Volume { get; private set; }

    public bool IsEstimated { get; private set; }

    /// <summary>On a read day, how many days the reading spans since the reading before it.</summary>
    public int DaysCovered { get; private set; }

    protected InjectionDailyVolume()
    {
    }

    internal InjectionDailyVolume(Guid id, Guid completionId, InjectionProduct product, MeterDay day, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        CompletionId = completionId;
        Product = product;
        Date = day.Date;
        Set(day);
    }

    internal bool Is(MeterDay day) => Volume == day.Volume && IsEstimated == day.IsEstimated && DaysCovered == day.DaysCovered;

    internal void Set(MeterDay day)
    {
        Volume = day.Volume;
        IsEstimated = day.IsEstimated;
        DaysCovered = day.DaysCovered;
    }
}

/// <summary>Saves and removes injection readings, keeping their rules. One reading per completion, product and day.</summary>
public class InjectionManager : DomainService
{
    private readonly IRepository<InjectionReading, Guid> _readings;
    private readonly EntryDay _day;

    public InjectionManager(IRepository<InjectionReading, Guid> readings, EntryDay day)
    {
        _readings = readings;
        _day = day;
    }

    public async Task<InjectionReading> SetAsync(
        Completion completion, InjectionProduct product, DateOnly date, InjectionValues values, bool mayChangeClosed, bool autoSave = true)
    {
        await _day.CheckAsync(completion, date, mayChangeClosed);
        if (!Enum.IsDefined(product))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.OutOfRange).WithData("Field", "Product");
        }

        foreach (var (value, field) in new (decimal? Value, string Field)[]
                 {
                     (values.Reading, "The reading"), (values.TubingPressure, "Tubing pressure"), (values.CasingPressure, "Casing pressure")
                 })
        {
            if (value < 0)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.NegativeValue).WithData("Field", field);
            }
        }

        if (values.Reading > GaugingConsts.MaxReading || Math.Abs(values.Adjustment) > GaugingConsts.MaxReading
            || values.TubingPressure > WellTestManager.MaxPressure || values.CasingPressure > WellTestManager.MaxPressure)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.OutOfRange).WithData("Field", "A figure");
        }

        var reading = await _readings.FirstOrDefaultAsync(x => x.CompletionId == completion.Id && x.Product == product && x.Date == date);
        var isNew = reading == null;
        reading ??= new InjectionReading(GuidGenerator.Create(), completion.Id, product, date, CurrentTenant.Id);
        reading.Reading = GaugingMath.Round(values.Reading);
        reading.Adjustment = GaugingMath.Round(values.Adjustment);
        reading.TubingPressure = values.TubingPressure;
        reading.CasingPressure = values.CasingPressure;
        reading.Comments = values.Comments.IsNullOrWhiteSpace() ? null : values.Comments!.Trim();
        return isNew ? await _readings.InsertAsync(reading, autoSave: autoSave) : await _readings.UpdateAsync(reading, autoSave: autoSave);
    }

    /// <summary>True when there was a reading to remove.</summary>
    public async Task<bool> RemoveAsync(
        Completion completion, InjectionProduct product, DateOnly date, bool mayChangeClosed, bool autoSave = true)
    {
        await _day.CheckAsync(completion, date, mayChangeClosed);
        var reading = await _readings.FirstOrDefaultAsync(x => x.CompletionId == completion.Id && x.Product == product && x.Date == date);
        if (reading == null)
        {
            return false;
        }

        await _readings.DeleteAsync(reading, autoSave: autoSave);
        return true;
    }
}

/// <summary>
/// Owns the stored daily injection volumes. An injection meter's day is worked out as a battery meter's
/// is: the reading less the one before it plus the adjustment; over a gap, equal shares each marked
/// estimated; a first reading gives its adjustment only. Each completion and product is a meter of its own.
/// </summary>
public class InjectionCalculator : DomainService
{
    private readonly IRepository<InjectionReading, Guid> _readings;
    private readonly IRepository<InjectionDailyVolume, Guid> _volumes;

    public InjectionCalculator(IRepository<InjectionReading, Guid> readings, IRepository<InjectionDailyVolume, Guid> volumes)
    {
        _readings = readings;
        _volumes = volumes;
    }

    /// <summary>
    /// A reading of the completion's meter for the product was added, changed or removed on the date.
    /// Recalculates from the day after the reading before it through the next reading after it.
    /// </summary>
    public async Task ChangedAsync(Guid completionId, InjectionProduct product, DateOnly date)
    {
        var query = (await _readings.GetQueryableAsync()).Where(x => x.CompletionId == completionId && x.Product == product);
        var before = await AsyncExecuter.FirstOrDefaultAsync(query.Where(x => x.Date < date).OrderByDescending(x => x.Date));
        var onTheDay = await AsyncExecuter.FirstOrDefaultAsync(query.Where(x => x.Date == date));
        var after = await AsyncExecuter.FirstOrDefaultAsync(query.Where(x => x.Date > date).OrderBy(x => x.Date));
        var start = before?.Date.AddDays(1) ?? date;
        var end = after?.Date ?? date;
        var readings = new[] { before, onTheDay, after }.Where(x => x != null).Select(x => x!).ToList();
        var existing = await _volumes.GetListAsync(x =>
            x.CompletionId == completionId && x.Product == product && x.Date >= start && x.Date <= end);
        await SyncAsync(completionId, product, existing, Days(completionId, readings, includeFirst: before == null), false);
    }

    /// <summary>Works out every stored volume of the completion again from its readings. Answers how many rows differed.</summary>
    public Task<int> RebuildAsync(Guid completionId) => RebuildAsync(completionId, false);

    /// <summary>True when a rebuild would change nothing.</summary>
    public async Task<bool> MatchesRebuildAsync(Guid completionId) => await RebuildAsync(completionId, true) == 0;

    private async Task<int> RebuildAsync(Guid completionId, bool dryRun)
    {
        var readings = await _readings.GetListAsync(x => x.CompletionId == completionId);
        var stored = await _volumes.GetListAsync(x => x.CompletionId == completionId);
        var differences = 0;
        foreach (var product in readings.Select(x => x.Product).Concat(stored.Select(x => x.Product)).Distinct().ToList())
        {
            var days = Days(completionId, readings.Where(x => x.Product == product).OrderBy(x => x.Date).ToList(), includeFirst: true);
            differences += await SyncAsync(completionId, product, stored.Where(x => x.Product == product).ToList(), days, dryRun);
        }

        return differences;
    }

    private static List<MeterDay> Days(Guid completionId, IReadOnlyList<InjectionReading> readings, bool includeFirst) =>
        GaugingRules.MeterDays(completionId, readings.Select(x => (x.Date, x.Reading, x.Adjustment)).ToList(), includeFirst).ToList();

    private async Task<int> SyncAsync(
        Guid completionId, InjectionProduct product, List<InjectionDailyVolume> existing, List<MeterDay> desired, bool dryRun)
    {
        var rows = existing.ToDictionary(x => x.Date);
        var changed = new List<InjectionDailyVolume>();
        var added = new List<InjectionDailyVolume>();
        foreach (var day in desired)
        {
            if (!rows.Remove(day.Date, out var row))
            {
                added.Add(new InjectionDailyVolume(GuidGenerator.Create(), completionId, product, day, CurrentTenant.Id));
            }
            else if (!row.Is(day))
            {
                changed.Add(row);
                if (!dryRun)
                {
                    row.Set(day);
                }
            }
        }

        var differences = changed.Count + added.Count + rows.Count;
        if (dryRun || differences == 0)
        {
            return differences;
        }

        if (rows.Count > 0)
        {
            await _volumes.DeleteManyAsync(rows.Values, autoSave: true);
        }

        if (changed.Count > 0)
        {
            await _volumes.UpdateManyAsync(changed, autoSave: true);
        }

        if (added.Count > 0)
        {
            await _volumes.InsertManyAsync(added, autoSave: true);
        }

        return differences;
    }
}
