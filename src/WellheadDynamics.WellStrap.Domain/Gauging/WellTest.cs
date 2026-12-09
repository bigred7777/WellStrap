using System;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.MultiTenancy;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>
/// What is entered for a well test. With <see cref="TestHours"/>, Oil, Water and Gas are what was measured
/// over those hours; without, they are the daily rates the test gave.
/// </summary>
public record WellTestValues(
    decimal? TestHours = null,
    decimal? Oil = null,
    decimal? Water = null,
    decimal? Gas = null,
    decimal? GasInjected = null,
    bool UseForAllocation = true,
    int? TubingPressure = null,
    int? CasingPressure = null,
    int? LinePressure = null,
    string? Choke = null,
    decimal? StrokesPerMinute = null,
    decimal? StrokeLength = null,
    string? Comments = null);

/// <summary>What a completion made when it was tested on a day, as daily rates, with the readings taken then.</summary>
public class WellTest : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid CompletionId { get; private set; }
    public DateOnly Date { get; private set; }

    /// <summary>How long the test ran, when it was entered as volumes. Null when the rates were typed.</summary>
    public decimal? TestHours { get; internal set; }

    /// <summary>What was measured over the test hours. Null when the rates were typed.</summary>
    public decimal? OilVolume { get; internal set; }

    public decimal? WaterVolume { get; internal set; }
    public decimal? GasVolume { get; internal set; }

    /// <summary>Lift gas put in during the test, taken off the gas measured.</summary>
    public decimal? GasInjected { get; internal set; }

    /// <summary>Barrels a day.</summary>
    public decimal OilRate { get; internal set; }

    public decimal WaterRate { get; internal set; }

    /// <summary>MCF a day.</summary>
    public decimal GasRate { get; internal set; }

    /// <summary>Whether the test may be used to share a battery's production among its wells.</summary>
    public bool UseForAllocation { get; internal set; }

    /// <summary>psi.</summary>
    public int? TubingPressure { get; internal set; }

    public int? CasingPressure { get; internal set; }
    public int? LinePressure { get; internal set; }

    /// <summary>As written at the well, such as 24/64.</summary>
    public string? Choke { get; internal set; }

    public decimal? StrokesPerMinute { get; internal set; }

    /// <summary>Inches.</summary>
    public decimal? StrokeLength { get; internal set; }

    public string? Comments { get; internal set; }

    protected WellTest()
    {
    }

    internal WellTest(Guid id, Guid completionId, DateOnly date, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        CompletionId = completionId;
        Date = date;
    }
}

/// <summary>Saves and removes well tests, keeping their rules. One test per completion and day.</summary>
public class WellTestManager : DomainService
{
    public const int MaxPressure = 100_000;

    private readonly IRepository<WellTest, Guid> _tests;
    private readonly EntryDay _day;

    public WellTestManager(IRepository<WellTest, Guid> tests, EntryDay day)
    {
        _tests = tests;
        _day = day;
    }

    public async Task<WellTest> SetAsync(
        Completion completion, DateOnly date, WellTestValues values, bool mayChangeClosed, bool autoSave = true)
    {
        await _day.CheckAsync(completion, date, mayChangeClosed);
        foreach (var (value, field) in new (decimal? Value, string Field)[]
                 {
                     (values.Oil, "Oil"), (values.Water, "Water"), (values.Gas, "Gas"), (values.GasInjected, "Gas injected"),
                     (values.StrokesPerMinute, "Strokes per minute"), (values.StrokeLength, "Stroke length"),
                     (values.TubingPressure, "Tubing pressure"), (values.CasingPressure, "Casing pressure"),
                     (values.LinePressure, "Line pressure")
                 })
        {
            if (value < 0)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.NegativeValue).WithData("Field", field);
            }
        }

        foreach (var (value, most, field) in new (decimal? Value, decimal Most, string Field)[]
                 {
                     (values.Oil, GaugingConsts.MaxVolume, "Oil"), (values.Water, GaugingConsts.MaxVolume, "Water"),
                     (values.Gas, GaugingConsts.MaxVolume, "Gas"), (values.GasInjected, GaugingConsts.MaxVolume, "Gas injected"),
                     (values.StrokesPerMinute, 999m, "Strokes per minute"), (values.StrokeLength, 9999m, "Stroke length"),
                     (values.TubingPressure, MaxPressure, "Tubing pressure"), (values.CasingPressure, MaxPressure, "Casing pressure"),
                     (values.LinePressure, MaxPressure, "Line pressure")
                 })
        {
            if (value > most)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.OutOfRange).WithData("Field", field);
            }
        }

        if (values.Oil == null && values.Water == null && values.Gas == null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.WellTests.NothingEntered);
        }

        var hours = values.TestHours;
        if (hours is <= 0 or > WellTestMath.MaxHours)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.WellTests.InvalidHours);
        }

        if (hours == null && values.GasInjected is > 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.WellTests.GasInjectedNeedsHours);
        }

        static decimal? Rounded(decimal? value) => value == null ? null : GaugingMath.Round(value.Value);
        var test = await _tests.FirstOrDefaultAsync(x => x.CompletionId == completion.Id && x.Date == date);
        var isNew = test == null;
        test ??= new WellTest(GuidGenerator.Create(), completion.Id, date, CurrentTenant.Id);
        if (hours == null)
        {
            // Rates as typed. Nothing of an earlier volumes entry is kept.
            test.TestHours = test.OilVolume = test.WaterVolume = test.GasVolume = test.GasInjected = null;
            test.OilRate = GaugingMath.Round(values.Oil ?? 0);
            test.WaterRate = GaugingMath.Round(values.Water ?? 0);
            test.GasRate = GaugingMath.Round(values.Gas ?? 0);
        }
        else
        {
            test.TestHours = GaugingMath.Round(hours.Value);
            test.OilVolume = Rounded(values.Oil);
            test.WaterVolume = Rounded(values.Water);
            test.GasVolume = Rounded(values.Gas);
            test.GasInjected = Rounded(values.GasInjected);
            var rates = WellTestMath.Rates(test.TestHours.Value, test.OilVolume, test.WaterVolume, test.GasVolume, test.GasInjected);
            (test.OilRate, test.WaterRate, test.GasRate) = (rates.Oil, rates.Water, rates.Gas);
        }

        test.UseForAllocation = values.UseForAllocation;
        test.TubingPressure = values.TubingPressure;
        test.CasingPressure = values.CasingPressure;
        test.LinePressure = values.LinePressure;
        test.Choke = values.Choke.IsNullOrWhiteSpace() ? null : Check.Length(values.Choke!.Trim(), nameof(values.Choke), GaugingConsts.MaxChokeLength);
        test.StrokesPerMinute = Rounded(values.StrokesPerMinute);
        test.StrokeLength = Rounded(values.StrokeLength);
        test.Comments = values.Comments.IsNullOrWhiteSpace() ? null : values.Comments!.Trim();
        return isNew ? await _tests.InsertAsync(test, autoSave: autoSave) : await _tests.UpdateAsync(test, autoSave: autoSave);
    }

    /// <summary>True when there was a test to remove.</summary>
    public async Task<bool> RemoveAsync(Completion completion, DateOnly date, bool mayChangeClosed, bool autoSave = true)
    {
        await _day.CheckAsync(completion, date, mayChangeClosed);
        var test = await _tests.FirstOrDefaultAsync(x => x.CompletionId == completion.Id && x.Date == date);
        if (test == null)
        {
            return false;
        }

        await _tests.DeleteAsync(test, autoSave: autoSave);
        return true;
    }
}
