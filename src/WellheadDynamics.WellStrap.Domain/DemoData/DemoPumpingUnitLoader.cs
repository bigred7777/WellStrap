using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.PumpingUnits;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Gives every third demo well a pumping unit and motor, with up to three yearly inspections. Makers
/// and sizes are made up, and everything follows from a well's place among the demo wells, so a load
/// gives the same units each time. A few units have a Fair or Poor part, a few were never inspected,
/// and those last looked at more than a year ago are overdue.
/// </summary>
public class DemoPumpingUnitLoader : DomainService
{
    public static readonly string[] Makers = { "Halvorsen", "Tamarack", "Brightwater", "Ostrander" };
    private static readonly string[] MotorMakers = { "Ridgeline", "Corvid" };
    private static readonly string[] Inspectors = { "D. Ortiz", "M. Reyes", "T. Lindqvist" };

    /// <summary>A size: its designation, the strokes it offers, gear ratio, unit sheave and the motor it usually has.</summary>
    public static readonly (string Designation, decimal[] Strokes, decimal GearRatio, decimal UnitSheave, decimal Horsepower)[] Sizes =
    {
        ("C-114D-143-64", new[] { 42m, 54, 64 }, 29.4m, 30, 15), ("C-160D-173-74", new[] { 54m, 64, 74 }, 28.7m, 33, 20),
        ("C-228D-213-86", new[] { 54m, 64, 74, 86 }, 28.9m, 36, 30), ("C-320D-256-120", new[] { 86m, 100, 120 }, 30.1m, 40, 50),
        ("C-456D-305-144", new[] { 106m, 124, 144 }, 29.0m, 44, 60)
    };

    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<PumpingUnit, Guid> _units;
    private readonly IRepository<PumpingUnitInspection, Guid> _inspections;
    private readonly PumpingUnitManager _manager;

    public DemoPumpingUnitLoader(
        IRepository<Well, Guid> wells, IRepository<Lease, Guid> leases, IRepository<Completion, Guid> completions, IRepository<PumpingUnit, Guid> units,
        IRepository<PumpingUnitInspection, Guid> inspections, PumpingUnitManager manager)
    {
        _wells = wells;
        _leases = leases;
        _completions = completions;
        _units = units;
        _inspections = inspections;
        _manager = manager;
    }

    public Task<bool> AnyAsync(List<Guid> wellIds) => _units.AnyAsync(x => wellIds.Contains(x.WellId));

    public async Task LoadAsync(List<Guid> wellIds)
    {
        var today = _manager.Today;
        var leases = (await _leases.GetListAsync()).ToDictionary(x => x.Id, x => x.Name);
        var wells = (await _wells.GetListAsync(x => wellIds.Contains(x.Id)))
            .OrderBy(x => leases.GetValueOrDefault(x.LeaseId), StringComparer.Ordinal).ThenBy(x => x.WellNumber, StringComparer.Ordinal).ToList();
        var completions = (await _completions.GetListAsync(x => wellIds.Contains(x.WellId), includeDetails: true)).ToLookup(x => x.WellId);
        var none = Enumerable.Repeat(new CounterweightValues(null, null, null), PumpingUnitConsts.CounterweightCount).ToList();

        for (var place = 0; place < wells.Count; place += 3)
        {
            var i = place / 3;
            var well = wells[place];
            var completion = completions[well.Id].OrderBy(x => x.Number).FirstOrDefault();
            if (completion == null)
            {
                continue;
            }

            var first = completion.Assignments.Count == 0 ? today.AddYears(-5) : completion.Assignments.Min(x => x.EffectiveDate);
            var setOn = first > today ? today : first;
            var size = Sizes[i % Sizes.Length];
            var stroke = size.Strokes[i % size.Strokes.Length];
            var motorSheave = 5.5m + (0.5m * (i % 4));
            var weight = new CounterweightValues($"{2 + (i % 3)}RO", i % 2 == 0 ? "2 × 3BS" : null, 4 + (i % 5 * 1.5m));
            var unit = await _manager.CreateAsync(well, completion.Id, new PumpingUnitValues(
                setOn, null, Makers[i % Makers.Length], "Conventional", size.Designation, null, null, null, size.Strokes, stroke, size.GearRatio,
                i % 5 == 0 ? UnitRotation.CounterClockwise : UnitRotation.Clockwise, Counterbalance.Crank, $"PU-{40000 + (i * 137)}", $"G-{22000 + (i * 91)}",
                Math.Min(today.Year, Math.Max(1975, setOn.Year - (i % 9))), i % 4 == 0 ? new[] { weight, weight, weight, weight } : none,
                MotorKind.Electric, MotorMakers[i % MotorMakers.Length], size.Horsepower, 1170, "326T", $"M-{88000 + (i * 53)}", motorSheave, size.UnitSheave, 2 + (i % 3),
                $"C-{120 + (i % 5 * 10)}", null));
            await _units.InsertAsync(unit, autoSave: true);

            // One in seven has never been looked at. The rest: one to three visits a year apart, the last within eighteen months.
            if (i % 7 == 3)
            {
                continue;
            }

            var last = today.AddMonths(-(i % 18)).AddDays(-(i % 20));
            for (var visit = i % 3; visit >= 0; visit--)
            {
                var date = last.AddMonths(-12 * visit);
                if (date < setOn)
                {
                    continue;
                }

                var grades = Enumerable.Repeat(PartGrade.Good, PumpingUnitConsts.PartCount).ToArray();
                string? comments = null;
                if (visit == 0 && i % 6 == 2)
                {
                    grades[i % PumpingUnitConsts.PartCount] = PartGrade.Fair;
                    comments = $"{PumpingUnitConsts.PartName((PumpingUnitPart)(i % PumpingUnitConsts.PartCount))}: watch at the next visit.";
                }

                if (visit == 0 && i % 12 == 5)
                {
                    grades[(i + 6) % PumpingUnitConsts.PartCount] = PartGrade.Poor;
                    comments = $"{PumpingUnitConsts.PartName((PumpingUnitPart)((i + 6) % PumpingUnitConsts.PartCount))}: needs work.";
                }

                var inspection = await _manager.AddInspectionAsync(unit, new InspectionValues(
                    date, Inspectors[(i + visit) % Inspectors.Length], "Llano Unit Service", Math.Max(1, (unit.ExpectedSpm ?? 8) - (0.1m * ((i + visit) % 3))), stroke,
                    i % 9 == 4 ? RunningMode.Hand : RunningMode.Auto, i % 9 == 4 ? null : 40 + (i * 7 % 50), grades, visit == 0 && i % 10 == 7, comments));
                await _inspections.InsertAsync(inspection, autoSave: true);
            }
        }
    }
}
