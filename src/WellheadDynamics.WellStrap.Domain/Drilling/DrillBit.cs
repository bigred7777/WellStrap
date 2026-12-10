using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Drilling;

public record BitValues(
    int Number, decimal? Size = null, string? Make = null, string? Type = null, string? SerialNumber = null,
    decimal? DepthIn = null, decimal? DepthOut = null, string? Comments = null);

public record BitRunValues(Guid BitId, decimal? Hours = null, decimal? Feet = null, decimal? WeightOnBit = null, int? RotaryRpm = null, int? MotorRpm = null);

/// <summary>A bit run in a drilling job: what it was and where it went in and came out. Size is inches; depths are feet.</summary>
public class DrillBit : Entity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellEventId { get; private set; }

    /// <summary>The rig's number for the bit, unique in its job.</summary>
    public int Number { get; private set; }

    public decimal? Size { get; private set; }
    public string? Make { get; private set; }
    public string? Type { get; private set; }
    public string? SerialNumber { get; private set; }
    public decimal? DepthIn { get; private set; }
    public decimal? DepthOut { get; private set; }
    public string? Comments { get; private set; }

    protected DrillBit()
    {
    }

    public DrillBit(Guid id, Guid wellId, Guid wellEventId, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellEventId = wellEventId;
    }

    /// <summary>Throws what <see cref="Set"/> would, changing nothing.</summary>
    public static void CheckValues(BitValues v)
    {
        DrillingCheck.Whole(v.Number, "Bit number", 1, DrillingConsts.MaxBitNumber);
        DrillingCheck.Figure(v.Size, "Size", DrillingConsts.MaxBitSize, 3);
        DrillingCheck.Figure(v.DepthIn, "Depth in", DrillingConsts.MaxDepth, 1);
        DrillingCheck.Figure(v.DepthOut, "Depth out", DrillingConsts.MaxDepth, 1);
        if (v.DepthOut < v.DepthIn)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.OutBeforeIn);
        }

        DrillingCheck.Text(v.Make, DrillingConsts.MaxBitTextLength);
        DrillingCheck.Text(v.Type, DrillingConsts.MaxBitTextLength);
        DrillingCheck.Text(v.SerialNumber, DrillingConsts.MaxBitTextLength);
        DrillingCheck.Text(v.Comments, DrillingConsts.MaxBitCommentsLength);
    }

    internal void Set(BitValues v)
    {
        CheckValues(v);
        Number = v.Number;
        Size = v.Size;
        Make = DrillingCheck.Text(v.Make, DrillingConsts.MaxBitTextLength);
        Type = DrillingCheck.Text(v.Type, DrillingConsts.MaxBitTextLength);
        SerialNumber = DrillingCheck.Text(v.SerialNumber, DrillingConsts.MaxBitTextLength);
        DepthIn = v.DepthIn;
        DepthOut = v.DepthOut;
        Comments = DrillingCheck.Text(v.Comments, DrillingConsts.MaxBitCommentsLength);
    }
}

/// <summary>What a bit did on one day: at most one line for a bit and a day. Weight on bit is thousands of pounds.</summary>
public class BitRun : Entity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellEventId { get; private set; }
    public Guid WellEventDayId { get; private set; }
    public Guid DrillBitId { get; private set; }
    public decimal? Hours { get; private set; }
    public decimal? Feet { get; private set; }
    public decimal? WeightOnBit { get; private set; }
    public int? RotaryRpm { get; private set; }
    public int? MotorRpm { get; private set; }

    protected BitRun()
    {
    }

    public BitRun(Guid id, Guid wellId, Guid wellEventId, Guid wellEventDayId, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellEventId = wellEventId;
        WellEventDayId = wellEventDayId;
    }

    /// <summary>Throws what <see cref="Set"/> would, changing nothing.</summary>
    public static void CheckValues(BitRunValues v)
    {
        DrillingCheck.Figure(v.Hours, "Hours", DrillingConsts.MaxRunHours, 1);
        DrillingCheck.Figure(v.Feet, "Feet", DrillingConsts.MaxRunFeet, 1);
        DrillingCheck.Figure(v.WeightOnBit, "Weight on bit", DrillingConsts.MaxWeightOnBit, 1);
        DrillingCheck.Whole(v.RotaryRpm, "Rotary RPM", 0, DrillingConsts.MaxRpm);
        DrillingCheck.Whole(v.MotorRpm, "Motor RPM", 0, DrillingConsts.MaxRpm);
    }

    internal void Set(BitRunValues v)
    {
        CheckValues(v);
        DrillBitId = v.BitId;
        Hours = v.Hours;
        Feet = v.Feet;
        WeightOnBit = v.WeightOnBit;
        RotaryRpm = v.RotaryRpm;
        MotorRpm = v.MotorRpm;
    }
}
