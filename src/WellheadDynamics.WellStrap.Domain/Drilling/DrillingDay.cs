using System;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Drilling;

/// <summary>What a daily drilling report says about its day, beyond the event day's date, hours and summary.</summary>
public record DrillingDayValues(
    TimeOnly StartTime, decimal? Depth = null, decimal? TrueVerticalDepth = null, string? PresentOperations = null,
    string? MudType = null, decimal? MudWeight = null, decimal? Viscosity = null, decimal? PlasticViscosity = null, decimal? YieldPoint = null,
    decimal? WaterLoss = null, decimal? Chlorides = null, decimal? Solids = null, string? Comments = null);

/// <summary>A line of a day's time log, as typed: when it ended, what the rig was doing, and how deep it was.</summary>
public record TimeLineValues(TimeOnly To, Guid OperationId, string? Description = null, decimal? Depth = null);

/// <summary>
/// The drilling figures of one day of a drilling job: how deep the hole was at the end of it, what the
/// rig was doing when the report was written, and a mud check. It sits beside the event's day and is
/// removed with it. Depths are feet; the mud weight is pounds per gallon.
/// </summary>
public class DrillingDay : Entity<Guid>, IMultiTenant
{
    public static readonly TimeOnly DefaultStart = new(6, 0);

    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellEventId { get; private set; }
    public Guid WellEventDayId { get; private set; }

    /// <summary>When the report's twenty-four hours begin. The time log counts from here.</summary>
    public TimeOnly StartTime { get; private set; }

    public decimal? Depth { get; private set; }
    public decimal? TrueVerticalDepth { get; private set; }
    public string? PresentOperations { get; private set; }
    public string? MudType { get; private set; }
    public decimal? MudWeight { get; private set; }
    public decimal? Viscosity { get; private set; }
    public decimal? PlasticViscosity { get; private set; }
    public decimal? YieldPoint { get; private set; }
    public decimal? WaterLoss { get; private set; }
    public decimal? Chlorides { get; private set; }
    public decimal? Solids { get; private set; }
    public string? Comments { get; private set; }

    protected DrillingDay()
    {
    }

    public DrillingDay(Guid id, Guid wellId, Guid wellEventId, Guid wellEventDayId, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellEventId = wellEventId;
        WellEventDayId = wellEventDayId;
        StartTime = DefaultStart;
    }

    /// <summary>Throws what <see cref="Set"/> would, changing nothing.</summary>
    public static void CheckValues(DrillingDayValues v)
    {
        DrillingManager.CheckQuarterHour(v.StartTime);
        DrillingCheck.Figure(v.Depth, "Depth", DrillingConsts.MaxDepth, 1);
        DrillingCheck.Figure(v.TrueVerticalDepth, "True vertical depth", DrillingConsts.MaxDepth, 1);
        DrillingCheck.Figure(v.MudWeight, "Mud weight", DrillingConsts.MaxMudWeight, 2);
        DrillingCheck.Figure(v.Viscosity, "Viscosity", DrillingConsts.MaxViscosity, 0);
        DrillingCheck.Figure(v.PlasticViscosity, "Plastic viscosity", DrillingConsts.MaxRheology, 0);
        DrillingCheck.Figure(v.YieldPoint, "Yield point", DrillingConsts.MaxRheology, 0);
        DrillingCheck.Figure(v.WaterLoss, "Water loss", DrillingConsts.MaxWaterLoss, 1);
        DrillingCheck.Figure(v.Chlorides, "Chlorides", DrillingConsts.MaxChlorides, 0);
        DrillingCheck.Figure(v.Solids, "Solids", DrillingConsts.MaxSolids, 1);
        DrillingCheck.Text(v.PresentOperations, DrillingConsts.MaxPresentOperationsLength);
        DrillingCheck.Text(v.MudType, DrillingConsts.MaxMudTypeLength);
        DrillingCheck.Text(v.Comments, DrillingConsts.MaxCommentsLength);
    }

    internal void Set(DrillingDayValues v)
    {
        CheckValues(v);
        StartTime = v.StartTime;
        Depth = v.Depth;
        TrueVerticalDepth = v.TrueVerticalDepth;
        PresentOperations = DrillingCheck.Text(v.PresentOperations, DrillingConsts.MaxPresentOperationsLength);
        MudType = DrillingCheck.Text(v.MudType, DrillingConsts.MaxMudTypeLength);
        MudWeight = v.MudWeight;
        Viscosity = v.Viscosity;
        PlasticViscosity = v.PlasticViscosity;
        YieldPoint = v.YieldPoint;
        WaterLoss = v.WaterLoss;
        Chlorides = v.Chlorides;
        Solids = v.Solids;
        Comments = DrillingCheck.Text(v.Comments, DrillingConsts.MaxCommentsLength);
    }
}

/// <summary>
/// One line of a day's time log. Only its end is kept, as minutes after the day's start: it began when
/// the line before it ended, so its hours are never typed and cannot disagree with its times.
/// </summary>
public class DrillingTimeLine : Entity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellEventId { get; private set; }
    public Guid WellEventDayId { get; private set; }

    /// <summary>From 1 to 1,440, on the quarter hour, and unlike any other line of the day.</summary>
    public int EndMinutes { get; internal set; }

    public Guid DrillingOperationId { get; private set; }
    public string? Description { get; private set; }
    public decimal? Depth { get; private set; }

    protected DrillingTimeLine()
    {
    }

    public DrillingTimeLine(Guid id, Guid wellId, Guid wellEventId, Guid wellEventDayId, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellEventId = wellEventId;
        WellEventDayId = wellEventDayId;
    }

    internal void Set(int endMinutes, Guid operationId, string? description, decimal? depth)
    {
        EndMinutes = endMinutes;
        DrillingOperationId = operationId;
        Description = DrillingCheck.Text(description, DrillingConsts.MaxDescriptionLength);
        Depth = DrillingCheck.Figure(depth, "Depth", DrillingConsts.MaxDepth, 1);
    }
}
