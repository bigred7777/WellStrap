using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Wells;

// The simpler downhole records. Each is created and changed through DownholeManager,
// which checks what it belongs to and what it refers to. Depths are feet, diameters inches.

/// <summary>A length of hole drilled at one bit size.</summary>
public class HoleSection : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellboreId { get; private set; }
    public decimal Top { get; private set; }
    public decimal Bottom { get; private set; }
    public decimal Diameter { get; private set; }
    public string? Comments { get; set; }

    protected HoleSection()
    {
    }

    internal HoleSection(Guid id, Guid wellId, Guid wellboreId, decimal top, decimal bottom, decimal diameter, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellboreId = wellboreId;
        Set(top, bottom, diameter);
    }

    internal void Set(decimal top, decimal bottom, decimal diameter)
    {
        DetailRules.Depth(top);
        DetailRules.Depth(bottom);
        if (bottom <= top)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Hole.BottomNotBelowTop);
        }

        Top = top;
        Bottom = bottom;
        Diameter = DetailRules.Diameter(diameter)!.Value;
    }

    /// <summary>Sections that only meet at a depth do not overlap.</summary>
    public bool Overlaps(decimal top, decimal bottom) => top < Bottom && Top < bottom;
}

public enum CementStageKind
{
    Lead = 1,
    Tail = 2
}

public record CementStageValues(
    CementStageKind Kind,
    int? Sacks = null,
    string? CementClass = null,
    decimal? SlurryWeight = null,
    decimal? Yield = null,
    string? Comments = null);

/// <summary>One slurry pumped during a cement job.</summary>
public class CementStage : AuditedEntity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid CementJobId { get; private set; }
    public int Sequence { get; private set; }
    public CementStageKind Kind { get; private set; }
    public int? Sacks { get; private set; }
    public string? CementClass { get; private set; }

    /// <summary>Pounds per gallon.</summary>
    public decimal? SlurryWeight { get; private set; }

    /// <summary>Cubic feet per sack.</summary>
    public decimal? Yield { get; private set; }

    public string? Comments { get; private set; }

    protected CementStage()
    {
    }

    internal CementStage(Guid id, Guid cementJobId, int sequence, CementStageValues values, Guid? tenantId)
        : base(id)
    {
        if (values.Sacks < 0 || values.SlurryWeight is < 0 or > 30 || values.Yield is < 0 or > 20 || !Enum.IsDefined(values.Kind))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Cement.InvalidStage);
        }

        TenantId = tenantId;
        CementJobId = cementJobId;
        Sequence = sequence;
        Kind = values.Kind;
        Sacks = values.Sacks;
        CementClass = DetailRules.Clean(values.CementClass);
        SlurryWeight = values.SlurryWeight;
        Yield = values.Yield;
        Comments = DetailRules.Clean(values.Comments);
    }
}

/// <summary>Cement placed over a depth range, usually behind a casing or liner string.</summary>
public class CementJob : AuditedAggregateRoot<Guid>, IMultiTenant
{
    private readonly List<CementStage> _stages = new();

    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellboreId { get; private set; }

    /// <summary>The casing or liner string this job cemented, when known.</summary>
    public Guid? StringId { get; internal set; }

    public decimal Top { get; private set; }
    public decimal Bottom { get; private set; }

    /// <summary>How the top of cement was determined.</summary>
    public Guid? TopMethodId { get; internal set; }

    public DateOnly? JobDate { get; internal set; }
    public string? Comments { get; set; }
    public IReadOnlyCollection<CementStage> Stages => _stages;

    protected CementJob()
    {
    }

    internal CementJob(Guid id, Guid wellId, Guid wellboreId, decimal top, decimal bottom, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellboreId = wellboreId;
        SetDepths(top, bottom);
    }

    internal void SetDepths(decimal top, decimal bottom)
    {
        DetailRules.Depth(top);
        DetailRules.Depth(bottom);
        if (bottom <= top)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Cement.BottomNotBelowTop);
        }

        Top = top;
        Bottom = bottom;
    }

    /// <summary>Replaces the stages with the given ones, in the order given.</summary>
    public void ReplaceStages(IEnumerable<CementStageValues> stages, Func<Guid> newId)
    {
        var replacement = stages.Select((values, index) => new CementStage(newId(), Id, index + 1, values, TenantId)).ToList();
        _stages.Clear();
        _stages.AddRange(replacement);
    }
}

public record PerforationValues(
    decimal Top,
    decimal Bottom,
    DateOnly? OpenedDate = null,
    DateOnly? ClosedDate = null,
    bool IsOpenHole = false,
    int? ShotsPerFoot = null,
    int? TotalShots = null,
    decimal? HoleDiameter = null,
    string? GunType = null,
    string? Name = null,
    string? Comments = null);

/// <summary>An interval open to a completion, by perforating or as open hole.</summary>
public class Perforation : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellboreId { get; private set; }
    public Guid CompletionId { get; private set; }
    public decimal Top { get; private set; }
    public decimal Bottom { get; private set; }
    public DateOnly? OpenedDate { get; private set; }

    /// <summary>The date it was squeezed or otherwise closed off.</summary>
    public DateOnly? ClosedDate { get; private set; }

    public bool IsOpenHole { get; private set; }
    public int? ShotsPerFoot { get; private set; }
    public int? TotalShots { get; private set; }
    public decimal? HoleDiameter { get; private set; }
    public string? GunType { get; private set; }
    public string? Name { get; private set; }
    public string? Comments { get; private set; }

    protected Perforation()
    {
    }

    internal Perforation(Guid id, Guid wellId, Guid wellboreId, Guid completionId, PerforationValues values, DateOnly today, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellboreId = wellboreId;
        CompletionId = completionId;
        Set(values, today);
    }

    internal void Set(PerforationValues values, DateOnly today)
    {
        DetailRules.Depth(values.Top);
        DetailRules.Depth(values.Bottom);
        if (values.Bottom < values.Top)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Perforations.BottomAboveTop);
        }

        DetailRules.NotFuture(values.OpenedDate, today);
        DetailRules.NotFuture(values.ClosedDate, today);
        if (values.ClosedDate < values.OpenedDate)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Perforations.ClosedBeforeOpened);
        }

        if (values.ShotsPerFoot is < 0 or > 99 || values.TotalShots < 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Perforations.InvalidShots);
        }

        Top = values.Top;
        Bottom = values.Bottom;
        OpenedDate = values.OpenedDate;
        ClosedDate = values.ClosedDate;
        IsOpenHole = values.IsOpenHole;
        ShotsPerFoot = values.ShotsPerFoot;
        TotalShots = values.TotalShots;
        HoleDiameter = DetailRules.Diameter(values.HoleDiameter);
        GunType = DetailRules.Clean(values.GunType);
        Name = DetailRules.Clean(values.Name);
        Comments = DetailRules.Clean(values.Comments);
    }

    /// <summary>Open from the date opened (when known) until the day before it was closed.</summary>
    public bool IsOpenOn(DateOnly date) =>
        (OpenedDate == null || OpenedDate <= date) && (ClosedDate == null || ClosedDate > date);
}

public record PlugValues(
    Guid PlugTypeId,
    decimal Top,
    decimal? Bottom = null,
    decimal? Diameter = null,
    bool BlocksWellbore = true,
    DateOnly? SetDate = null,
    DateOnly? RemovedDate = null,
    string? Comments = null);

/// <summary>Something set or left in the wellbore: a plug, a packer, a fish, fill.</summary>
public class Plug : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellboreId { get; private set; }
    public Guid PlugTypeId { get; private set; }
    public decimal Top { get; private set; }
    public decimal? Bottom { get; private set; }
    public decimal? Diameter { get; private set; }
    public bool BlocksWellbore { get; private set; }
    public DateOnly? SetDate { get; private set; }
    public DateOnly? RemovedDate { get; private set; }
    public string? Comments { get; private set; }

    protected Plug()
    {
    }

    internal Plug(Guid id, Guid wellId, Guid wellboreId, PlugValues values, DateOnly today, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellboreId = wellboreId;
        Set(values, today);
    }

    internal void Set(PlugValues values, DateOnly today)
    {
        DetailRules.Depth(values.Top);
        DetailRules.Depth(values.Bottom);
        if (values.Bottom < values.Top)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Plugs.BottomAboveTop);
        }

        DetailRules.NotFuture(values.SetDate, today);
        DetailRules.NotFuture(values.RemovedDate, today);
        if (values.RemovedDate < values.SetDate)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Plugs.RemovedBeforeSet);
        }

        PlugTypeId = values.PlugTypeId;
        Top = values.Top;
        Bottom = values.Bottom;
        Diameter = DetailRules.Diameter(values.Diameter);
        BlocksWellbore = values.BlocksWellbore;
        SetDate = values.SetDate;
        RemovedDate = values.RemovedDate;
        Comments = DetailRules.Clean(values.Comments);
    }

    public bool IsInHoleOn(DateOnly date) =>
        (SetDate == null || SetDate <= date) && (RemovedDate == null || RemovedDate > date);
}

/// <summary>Where a wellbore enters a named formation.</summary>
public class FormationTop : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid WellboreId { get; private set; }
    public Guid FormationId { get; internal set; }
    public decimal Top { get; private set; }
    public decimal? Bottom { get; private set; }
    public string? Comments { get; set; }

    protected FormationTop()
    {
    }

    internal FormationTop(Guid id, Guid wellId, Guid wellboreId, Guid formationId, decimal top, decimal? bottom, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellboreId = wellboreId;
        FormationId = formationId;
        SetDepths(top, bottom);
    }

    internal void SetDepths(decimal top, decimal? bottom)
    {
        DetailRules.Depth(top);
        DetailRules.Depth(bottom);
        if (bottom < top)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Formations.BottomAboveTop);
        }

        Top = top;
        Bottom = bottom;
    }
}

public enum FluidLevelKind
{
    /// <summary>Measured while the well was producing.</summary>
    Producing = 1,

    /// <summary>Measured with the well shut in.</summary>
    Static = 2
}

public record FluidLevelValues(DateOnly Date, decimal Depth, FluidLevelKind Kind, bool IsStable = true, string? Comments = null);

/// <summary>A measured depth to fluid in a completion's annulus.</summary>
public class FluidLevel : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid CompletionId { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal Depth { get; private set; }
    public FluidLevelKind Kind { get; private set; }
    public bool IsStable { get; private set; }
    public string? Comments { get; private set; }

    protected FluidLevel()
    {
    }

    internal FluidLevel(Guid id, Guid wellId, Guid completionId, FluidLevelValues values, DateOnly today, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        CompletionId = completionId;
        Set(values, today);
    }

    internal void Set(FluidLevelValues values, DateOnly today)
    {
        Date = DetailRules.NotFuture(values.Date, today);
        Depth = DetailRules.Depth(values.Depth);
        Kind = values.Kind;
        IsStable = values.IsStable;
        Comments = DetailRules.Clean(values.Comments);
    }
}
