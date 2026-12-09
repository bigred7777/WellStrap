using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Uow;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>A demo completion as the plan knows it, with the id it has in this tenant.</summary>
public record DemoCompletionRef(Guid Id, DemoCompletionInfo Info);

/// <summary>
/// Writes a demo plan of well tests and injection readings onto the current tenant's demo wells,
/// through the same rules real entries go through, and then works out the injection volumes. Wells,
/// their detail and battery gauging are not touched.
/// </summary>
public class DemoTestLoader : DomainService
{
    /// <summary>Completions written between saves.</summary>
    private const int BatchSize = 20;

    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<CompletionStatus, Guid> _statuses;
    private readonly IRepository<CompletionClass, Guid> _classes;
    private readonly IRepository<LiftType, Guid> _liftTypes;
    private readonly IRepository<WellTest, Guid> _tests;
    private readonly IRepository<InjectionReading, Guid> _readings;
    private readonly WellTestManager _testManager;
    private readonly InjectionManager _injectionManager;
    private readonly InjectionCalculator _calculator;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ILoadSession _session;

    public DemoTestLoader(
        IRepository<Well, Guid> wells,
        IRepository<Lease, Guid> leases,
        IRepository<Completion, Guid> completions,
        IRepository<CompletionStatus, Guid> statuses,
        IRepository<CompletionClass, Guid> classes,
        IRepository<LiftType, Guid> liftTypes,
        IRepository<WellTest, Guid> tests,
        IRepository<InjectionReading, Guid> readings,
        WellTestManager testManager,
        InjectionManager injectionManager,
        InjectionCalculator calculator,
        IUnitOfWorkManager unitOfWorkManager,
        ILoadSession session)
    {
        _wells = wells;
        _leases = leases;
        _completions = completions;
        _statuses = statuses;
        _classes = classes;
        _liftTypes = liftTypes;
        _tests = tests;
        _readings = readings;
        _testManager = testManager;
        _injectionManager = injectionManager;
        _calculator = calculator;
        _unitOfWorkManager = unitOfWorkManager;
        _session = session;
    }

    /// <summary>True when any completion of these wells already has a well test or an injection reading.</summary>
    public async Task<bool> AnyEntriesAsync(List<Guid> wellIds)
    {
        var ids = (await _completions.GetListAsync(x => wellIds.Contains(x.WellId))).Select(x => x.Id).ToList();
        return await _tests.AnyAsync(x => ids.Contains(x.CompletionId)) || await _readings.AnyAsync(x => ids.Contains(x.CompletionId));
    }

    /// <summary>The demo wells' completions as they stand now: what each is today, and since when.</summary>
    public async Task<List<DemoCompletionRef>> ReadCompletionsAsync()
    {
        var wells = (await _wells.GetListAsync(x => x.Comments != null && x.Comments.StartsWith(DemoDetailLoader.DemoComment), includeDetails: true))
            .ToDictionary(x => x.Id);
        var wellIds = wells.Keys.ToList();
        var leases = (await _leases.GetListAsync()).ToDictionary(x => x.Id, x => x.Name);
        var active = (await _statuses.GetListAsync(x => x.IsProducing)).Select(x => x.Id).ToHashSet();
        var classes = (await _classes.GetListAsync()).ToDictionary(x => x.Id);
        var lifts = (await _liftTypes.GetListAsync()).ToDictionary(x => x.Id, x => x.Code);

        return (await _completions.GetListAsync(x => wellIds.Contains(x.WellId), includeDetails: true))
            .Where(x => x.Assignments.Count > 0)
            .Select(x =>
            {
                var well = wells[x.WellId];
                var now = x.Assignments.OrderByDescending(a => a.EffectiveDate).First();
                var itsClass = now.ClassId != null ? classes.GetValueOrDefault(now.ClassId.Value) : null;
                return new DemoCompletionRef(x.Id, new DemoCompletionInfo(
                    leases.GetValueOrDefault(well.LeaseId) ?? "", well.WellNumber,
                    well.Wellbores.FirstOrDefault(b => b.Id == x.WellboreId)?.Number ?? 1, x.Number, active.Contains(now.StatusId),
                    itsClass?.IsProducing ?? false, itsClass?.IsInjection ?? false, itsClass?.Code,
                    now.LiftTypeId != null ? lifts.GetValueOrDefault(now.LiftTypeId.Value) : null, now.EffectiveDate,
                    ProducingPeriods(x, active, classes)));
            })
            .OrderBy(x => x.Info.LeaseName, StringComparer.Ordinal).ThenBy(x => x.Info.WellNumber, StringComparer.Ordinal).ThenBy(x => x.Info.Wellbore).ThenBy(x => x.Info.Number)
            .ToList();
    }

    /// <summary>The stretches of a completion's history in which it was active and of a producing class, oldest first.</summary>
    private static List<DemoPeriod> ProducingPeriods(Completion completion, HashSet<Guid> active, Dictionary<Guid, CompletionClass> classes)
    {
        var periods = new List<DemoPeriod>();
        var history = completion.Assignments.OrderBy(x => x.EffectiveDate).ToList();
        for (var i = 0; i < history.Count; i++)
        {
            var row = history[i];
            var produces = active.Contains(row.StatusId) && row.ClassId != null && classes.TryGetValue(row.ClassId.Value, out var itsClass)
                           && itsClass.IsProducing;
            if (!produces)
            {
                continue;
            }

            var to = i + 1 < history.Count ? history[i + 1].EffectiveDate.AddDays(-1) : DateOnly.MaxValue;
            if (periods.Count > 0 && periods[^1].To.AddDays(1) == row.EffectiveDate)
            {
                // Still producing across a change of battery or lift: one stretch.
                periods[^1] = periods[^1] with { To = to };
            }
            else
            {
                periods.Add(new DemoPeriod(row.EffectiveDate, to));
            }
        }

        return periods;
    }

    public async Task LoadAsync(DemoTestPlan plan, IReadOnlyList<DemoCompletionRef> completions)
    {
        var ids = completions.ToDictionary(x => (x.Info.LeaseName, x.Info.WellNumber, x.Info.Wellbore, x.Info.Number), x => x.Id);
        var written = 0;
        foreach (var planned in plan.Completions.Where(x => x.Tests.Count > 0 || x.Meters.Count > 0))
        {
            if (!ids.TryGetValue((planned.LeaseName, planned.WellNumber, planned.Wellbore, planned.Number), out var id))
            {
                continue;
            }

            var completion = await _completions.GetAsync(id);
            foreach (var test in planned.Tests)
            {
                await _testManager.SetAsync(
                    completion, test.Date,
                    new WellTestValues(
                        test.Hours, test.Oil, test.Water, test.Gas, test.GasInjected, test.UseForAllocation, test.TubingPressure,
                        test.CasingPressure, test.LinePressure, test.Choke, test.StrokesPerMinute, test.StrokeLength, test.Comments),
                    true, autoSave: false);
            }

            foreach (var meter in planned.Meters)
            {
                foreach (var reading in meter.Readings)
                {
                    await _injectionManager.SetAsync(
                        completion, meter.Product, reading.Date,
                        new InjectionValues(reading.Reading, reading.Adjustment, reading.TubingPressure, reading.CasingPressure, reading.Comments),
                        true, autoSave: false);
                }
            }

            if (planned.Meters.Count > 0)
            {
                await _unitOfWorkManager.Current!.SaveChangesAsync();
                await _calculator.RebuildAsync(id);
            }

            if (++written % BatchSize == 0)
            {
                await _session.SaveAndReleaseAsync();
            }
        }

        await _session.SaveAndReleaseAsync();
    }
}
