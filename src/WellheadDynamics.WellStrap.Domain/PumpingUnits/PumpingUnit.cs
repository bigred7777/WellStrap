using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.PumpingUnits;

/// <summary>The weights on one crank position, typed as found. The distance is inches from the end of the crank.</summary>
public record CounterweightValues(string? Main, string? Auxiliary, decimal? FromEnd);

/// <summary>
/// A unit's nameplate, motor and drive. Torque is thousand inch-pounds, structure hundred pounds, and
/// strokes and sheaves inches. Counterweights are four, in order: lead left, lead right, lag left, lag right.
/// </summary>
public record PumpingUnitValues(
    DateOnly SetOn, DateOnly? TakenOff, string? Maker, string? Type, string? Designation, decimal? PeakTorque, decimal? StructureRating, decimal? MaxStroke,
    IReadOnlyList<decimal> Strokes, decimal? StrokeInUse, decimal? GearRatio, UnitRotation? Rotation, Counterbalance? Counterbalance, string? SerialNumber,
    string? GearboxSerial, int? YearBuilt, IReadOnlyList<CounterweightValues> Counterweights, MotorKind? MotorKind, string? MotorMaker, decimal? Horsepower,
    decimal? MotorRpm, string? MotorFrame, string? MotorSerial, decimal? MotorSheave, decimal? UnitSheave, int? BeltCount, string? BeltSize, string? Comments);

/// <summary>One crank position's weights as stored. Empty when nothing was typed for it.</summary>
public class Counterweight
{
    public string? Main { get; private set; }
    public string? Auxiliary { get; private set; }
    public decimal? FromEnd { get; private set; }

    protected Counterweight()
    {
    }

    public Counterweight(CounterweightValues values)
    {
        Main = UnitCheck.Text(values.Main, PumpingUnitConsts.MaxWeightLength);
        Auxiliary = UnitCheck.Text(values.Auxiliary, PumpingUnitConsts.MaxWeightLength);
        FromEnd = UnitCheck.Figure(values.FromEnd, "Distance from the end of the crank", 999);
    }

    public CounterweightValues Values => new(Main, Auxiliary, FromEnd);
}

internal static class UnitCheck
{
    public static string? Text(string? text, int max)
    {
        var trimmed = text?.Trim();
        return trimmed.IsNullOrEmpty() ? null : Check.Length(trimmed, nameof(text), max);
    }

    public static decimal? Figure(decimal? value, string field, decimal max)
    {
        if (value < 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.NegativeFigure).WithData("Field", field);
        }

        if (value > max)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.FigureTooLarge).WithData("Field", field).WithData("Max", max.ToString("#,0"));
        }

        return value;
    }
}

/// <summary>
/// The pumping unit standing over a completion, with the motor that drives it. It is dated: a
/// completion has one at a time and keeps the ones it had. The nameplate is typed here once, and each
/// inspection carries only what was measured and seen that day.
/// </summary>
public class PumpingUnit : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid CompletionId { get; private set; }

    public DateOnly SetOn { get; private set; }

    /// <summary>The last day it stood. Empty while it stands.</summary>
    public DateOnly? TakenOff { get; private set; }

    public string? Maker { get; private set; }
    public string? Type { get; private set; }

    /// <summary>As on the nameplate, for example C-228D-213-86.</summary>
    public string? Designation { get; private set; }

    public decimal? PeakTorque { get; private set; }
    public decimal? StructureRating { get; private set; }
    public decimal? MaxStroke { get; private set; }

    /// <summary>The stroke lengths the unit offers, ascending, as "54,64,86".</summary>
    public string StrokesText { get; private set; } = "";

    public decimal? StrokeInUse { get; private set; }
    public decimal? GearRatio { get; private set; }
    public UnitRotation? Rotation { get; private set; }
    public Counterbalance? Counterbalance { get; private set; }
    public string? SerialNumber { get; private set; }
    public string? GearboxSerial { get; private set; }
    public int? YearBuilt { get; private set; }

    public Counterweight LeadLeft { get; private set; } = null!;
    public Counterweight LeadRight { get; private set; } = null!;
    public Counterweight LagLeft { get; private set; } = null!;
    public Counterweight LagRight { get; private set; } = null!;

    public MotorKind? MotorKind { get; private set; }
    public string? MotorMaker { get; private set; }
    public decimal? Horsepower { get; private set; }
    public decimal? MotorRpm { get; private set; }
    public string? MotorFrame { get; private set; }
    public string? MotorSerial { get; private set; }
    public decimal? MotorSheave { get; private set; }
    public decimal? UnitSheave { get; private set; }
    public int? BeltCount { get; private set; }
    public string? BeltSize { get; private set; }
    public string? Comments { get; private set; }

    public IReadOnlyList<decimal> Strokes =>
        StrokesText.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => decimal.Parse(x, CultureInfo.InvariantCulture)).ToList();

    /// <summary>Lead left, lead right, lag left, lag right. A position nothing was typed for is empty, not missing.</summary>
    public IReadOnlyList<CounterweightValues> Counterweights =>
        new[] { LeadLeft, LeadRight, LagLeft, LagRight }.Select(x => x?.Values ?? new CounterweightValues(null, null, null)).ToList();

    public decimal? ExpectedSpm => PumpingUnitRules.ExpectedSpm(MotorRpm, MotorSheave, UnitSheave, GearRatio);

    protected PumpingUnit()
    {
    }

    public PumpingUnit(Guid id, Guid wellId, Guid completionId, PumpingUnitValues values, DateOnly today, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        CompletionId = completionId;
        Set(values, today);
    }

    public void Set(PumpingUnitValues v, DateOnly today)
    {
        if (v.TakenOff < v.SetOn)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.TakenOffBeforeSetOn);
        }

        if (v.Strokes.Count > PumpingUnitConsts.MaxStrokes)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.TooManyStrokes).WithData("Max", PumpingUnitConsts.MaxStrokes);
        }

        if (v.Strokes.Append(v.StrokeInUse ?? 1).Any(x => x <= 0 || x > PumpingUnitConsts.MaxStrokeInches))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.StrokeOutOfRange).WithData("Max", PumpingUnitConsts.MaxStrokeInches);
        }

        var strokes = PumpingUnitRules.Strokes(v.Strokes);
        if (v.StrokeInUse != null && strokes.Count > 0 && !strokes.Contains(v.StrokeInUse.Value))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.StrokeNotOffered);
        }

        if (v.YearBuilt != null && (v.YearBuilt < 1900 || v.YearBuilt > today.Year + 1))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.YearOutOfRange).WithData("Max", today.Year + 1);
        }

        if (v.Counterweights.Count != PumpingUnitConsts.CounterweightCount)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.WrongWeightCount);
        }

        // Everything is checked before anything is kept, so a refusal leaves the unit as it was.
        var weights = v.Counterweights.Select(x => new Counterweight(x)).ToList();
        var designation = UnitCheck.Text(v.Designation, PumpingUnitConsts.MaxDesignationLength);
        var ratings = PumpingUnitRules.Ratings(designation);
        var figures = new
        {
            Torque = UnitCheck.Figure(v.PeakTorque, "Peak torque", 9999) ?? ratings?.Torque,
            Structure = UnitCheck.Figure(v.StructureRating, "Structure rating", 9999) ?? ratings?.Structure,
            Stroke = UnitCheck.Figure(v.MaxStroke, "Maximum stroke", PumpingUnitConsts.MaxStrokeInches) ?? ratings?.Stroke,
            Ratio = UnitCheck.Figure(v.GearRatio, "Gear ratio", 999),
            Horsepower = UnitCheck.Figure(v.Horsepower, "Horsepower", 9999),
            Rpm = UnitCheck.Figure(v.MotorRpm, "Motor speed", 9999),
            MotorSheave = UnitCheck.Figure(v.MotorSheave, "Motor sheave", 999),
            UnitSheave = UnitCheck.Figure(v.UnitSheave, "Unit sheave", 999),
            Belts = (int?)UnitCheck.Figure(v.BeltCount, "Belts", 99)
        };
        var text = new
        {
            Maker = UnitCheck.Text(v.Maker, PumpingUnitConsts.MaxNameLength),
            Type = UnitCheck.Text(v.Type, PumpingUnitConsts.MaxNameLength),
            Serial = UnitCheck.Text(v.SerialNumber, PumpingUnitConsts.MaxSerialLength),
            Gearbox = UnitCheck.Text(v.GearboxSerial, PumpingUnitConsts.MaxSerialLength),
            MotorMaker = UnitCheck.Text(v.MotorMaker, PumpingUnitConsts.MaxNameLength),
            Frame = UnitCheck.Text(v.MotorFrame, PumpingUnitConsts.MaxSerialLength),
            MotorSerial = UnitCheck.Text(v.MotorSerial, PumpingUnitConsts.MaxSerialLength),
            BeltSize = UnitCheck.Text(v.BeltSize, PumpingUnitConsts.MaxSerialLength),
            Comments = UnitCheck.Text(v.Comments, PumpingUnitConsts.MaxCommentsLength)
        };

        SetOn = v.SetOn;
        TakenOff = v.TakenOff;
        Maker = text.Maker;
        Type = text.Type;
        Designation = designation;
        PeakTorque = figures.Torque;
        StructureRating = figures.Structure;
        MaxStroke = figures.Stroke;
        StrokesText = string.Join(",", strokes.Select(x => x.ToString(CultureInfo.InvariantCulture)));
        StrokeInUse = v.StrokeInUse;
        GearRatio = figures.Ratio;
        Rotation = v.Rotation;
        Counterbalance = v.Counterbalance;
        SerialNumber = text.Serial;
        GearboxSerial = text.Gearbox;
        YearBuilt = v.YearBuilt;
        (LeadLeft, LeadRight, LagLeft, LagRight) = (weights[0], weights[1], weights[2], weights[3]);
        MotorKind = v.MotorKind;
        MotorMaker = text.MotorMaker;
        Horsepower = figures.Horsepower;
        MotorRpm = figures.Rpm;
        MotorFrame = text.Frame;
        MotorSerial = text.MotorSerial;
        MotorSheave = figures.MotorSheave;
        UnitSheave = figures.UnitSheave;
        BeltCount = figures.Belts;
        BeltSize = text.BeltSize;
        Comments = text.Comments;
    }

    internal void TakeOff(DateOnly takenOff)
    {
        if (takenOff < SetOn)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.PumpingUnit.TakenOffBeforeSetOn);
        }

        TakenOff = takenOff;
    }
}
