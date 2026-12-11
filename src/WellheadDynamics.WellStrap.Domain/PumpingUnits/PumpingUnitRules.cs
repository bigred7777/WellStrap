using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WellheadDynamics.WellStrap.PumpingUnits;

/// <summary>
/// Everything that is worked out about a pumping unit. Nothing here is stored: the tab and the reports
/// both ask these, so they cannot differ.
/// </summary>
public static class PumpingUnitRules
{
    // Letters, then torque (often with a letter after it for the gearbox), structure and stroke: C-228D-213-86.
    private static readonly Regex Designation = new(@"^[A-Za-z]+-(\d{1,4})[A-Za-z]?-(\d{1,4})-(\d{1,3})$", RegexOptions.Compiled);

    /// <summary>
    /// Peak torque (thousand inch-pounds), structure rating (hundred pounds) and maximum stroke (inches)
    /// as a nameplate designation gives them, or nothing when it is not written the usual way.
    /// </summary>
    public static (decimal Torque, decimal Structure, decimal Stroke)? Ratings(string? designation)
    {
        var match = Designation.Match(designation?.Trim() ?? "");
        if (!match.Success)
        {
            return null;
        }

        var (torque, structure, stroke) = (decimal.Parse(match.Groups[1].Value), decimal.Parse(match.Groups[2].Value), decimal.Parse(match.Groups[3].Value));
        return torque > 0 && structure > 0 && stroke > 0 ? (torque, structure, stroke) : null;
    }

    /// <summary>Strokes per minute the motor's speed gives through the two sheaves and the gearbox, when all four are known.</summary>
    public static decimal? ExpectedSpm(decimal? motorRpm, decimal? motorSheave, decimal? unitSheave, decimal? gearRatio) =>
        motorRpm > 0 && motorSheave > 0 && unitSheave > 0 && gearRatio > 0
            ? Math.Round(motorRpm.Value * motorSheave.Value / (unitSheave.Value * gearRatio.Value), 1, MidpointRounding.AwayFromZero)
            : null;

    public static IReadOnlyList<decimal> Strokes(IEnumerable<decimal> offered) => offered.Distinct().OrderBy(x => x).ToList();

    /// <summary>A unit stands from the day it is set on through the day it is taken off.</summary>
    public static bool Stood(DateOnly setOn, DateOnly? takenOff, DateOnly date) => date >= setOn && (takenOff == null || date <= takenOff);

    public static bool SharesADay(DateOnly setOn, DateOnly? takenOff, DateOnly otherSetOn, DateOnly? otherTakenOff) =>
        (otherTakenOff == null || setOn <= otherTakenOff) && (takenOff == null || otherSetOn <= takenOff);

    /// <summary>Poor if any part is, else Fair, else Good; nothing when no part was graded.</summary>
    public static PartGrade? Worst(IReadOnlyList<PartGrade> grades)
    {
        var worst = grades.Count == 0 ? PartGrade.NotChecked : grades.Max();
        return worst == PartGrade.NotChecked ? null : worst;
    }

    /// <summary>When the unit should next be looked at. One that has been taken off is never due.</summary>
    public static DateOnly? Due(DateOnly setOn, DateOnly? takenOff, DateOnly? lastInspection, int intervalMonths) =>
        takenOff != null ? null : (lastInspection ?? setOn).AddMonths(intervalMonths);

    public static int? DaysOverdue(DateOnly? due, DateOnly today) => due != null && due < today ? today.DayNumber - due.Value.DayNumber : null;

    /// <summary>The parts found Poor, then those found Fair, each in the parts' own order: "Tail bearing (Poor) · Brake (Fair)".</summary>
    public static string Found(IReadOnlyList<PartGrade> grades) => string.Join(" · ", new[] { PartGrade.Poor, PartGrade.Fair }
        .SelectMany(grade => grades.Select((x, index) => (Grade: x, Part: (PumpingUnitPart)index)).Where(x => x.Grade == grade)
            .Select(x => $"{PumpingUnitConsts.PartName(x.Part)} ({grade})")));
}
