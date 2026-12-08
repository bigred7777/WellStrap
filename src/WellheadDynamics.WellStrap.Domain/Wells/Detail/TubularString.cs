using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>
/// A string of casing, liner, tubing or rods: an ordered list of components run into a wellbore on
/// a date and, perhaps, pulled on a later one. Casing and liners belong to the wellbore; tubing and
/// rods to one of its completions.
/// </summary>
public class TubularString : AuditedAggregateRoot<Guid>, IMultiTenant
{
    private readonly List<StringComponent> _components = new();

    public Guid? TenantId { get; private set; }

    public Guid WellId { get; private set; }

    public Guid WellboreId { get; private set; }

    public Guid? CompletionId { get; private set; }

    public Guid StringTypeId { get; private set; }

    /// <summary>The kind of its type, kept here so the components can be checked against it.</summary>
    public StringKind Kind { get; private set; }

    public DateOnly RunDate { get; private set; }

    public DateOnly? PulledDate { get; private set; }

    /// <summary>Depth of the top of the string: 0 when hung at surface, the liner-top depth for a liner.</summary>
    public decimal TopDepth { get; private set; }

    public string? Comments { get; set; }

    public IReadOnlyCollection<StringComponent> Components => _components;

    protected TubularString()
    {
    }

    /// <summary>Use <see cref="StringManager"/>, which checks the type, the owner and the other strings.</summary>
    internal TubularString(
        Guid id, Guid wellId, Guid wellboreId, Guid? completionId, Guid stringTypeId, StringKind kind,
        DateOnly runDate, decimal topDepth, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        WellboreId = wellboreId;
        CompletionId = completionId;
        SetType(stringTypeId, kind);
        SetDates(runDate, null);
        SetTopDepth(topDepth);
    }

    internal void SetType(Guid stringTypeId, StringKind kind)
    {
        if (_components.Count > 0 && kind != Kind)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.KindChangeWithComponents);
        }

        var needsCompletion = kind is StringKind.Tubing or StringKind.Rods;
        if (needsCompletion && CompletionId == null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.CompletionRequired);
        }

        if (!needsCompletion && CompletionId != null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.CompletionNotAllowed);
        }

        StringTypeId = stringTypeId;
        Kind = kind;
    }

    internal void SetDates(DateOnly runDate, DateOnly? pulledDate)
    {
        if (pulledDate < runDate)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.PulledBeforeRun);
        }

        RunDate = runDate;
        PulledDate = pulledDate;
    }

    internal void SetTopDepth(decimal topDepth)
    {
        TopDepth = DetailRules.Depth(topDepth);
    }

    /// <summary>In the hole from the run date until the day before it was pulled.</summary>
    public bool IsInHoleOn(DateOnly date) => RunDate <= date && (PulledDate == null || PulledDate > date);

    /// <summary>Whether this string and another were ever in the hole on the same day.</summary>
    public bool OverlapsInTime(DateOnly otherRun, DateOnly? otherPulled)
    {
        var thisEnd = PulledDate ?? DateOnly.MaxValue;
        var otherEnd = otherPulled ?? DateOnly.MaxValue;
        return RunDate < otherEnd && otherRun < thisEnd;
    }

    internal StringComponent AddComponent(Guid id, ComponentValues values, int? atSequence = null)
    {
        var sequence = atSequence ?? _components.Count + 1;
        if (sequence < 1 || sequence > _components.Count + 1)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.InvalidSequence);
        }

        foreach (var below in _components.Where(x => x.Sequence >= sequence))
        {
            below.Sequence++;
        }

        var component = new StringComponent(id, Id, sequence, values, TenantId);
        _components.Add(component);
        return component;
    }

    internal void ChangeComponent(Guid componentId, ComponentValues values)
    {
        GetComponent(componentId).Set(values);
    }

    public void MoveComponent(Guid componentId, int toSequence)
    {
        var component = GetComponent(componentId);
        if (toSequence < 1 || toSequence > _components.Count)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Strings.InvalidSequence);
        }

        var ordered = Ordered().Where(x => x.Id != componentId).ToList();
        ordered.Insert(toSequence - 1, component);
        Renumber(ordered);
    }

    public void RemoveComponent(Guid componentId)
    {
        var component = GetComponent(componentId);
        _components.Remove(component);
        Renumber(Ordered());
    }

    public StringComponent GetComponent(Guid componentId)
    {
        return _components.FirstOrDefault(x => x.Id == componentId)
               ?? throw new EntityNotFoundException(typeof(StringComponent), componentId);
    }

    /// <summary>
    /// Each component's top and bottom, top of string first: the string's top depth plus the lengths above it.
    /// </summary>
    public IReadOnlyList<ComponentDepth> ComputeDepths()
    {
        var result = new List<ComponentDepth>(_components.Count);
        var depth = TopDepth;
        foreach (var component in Ordered())
        {
            result.Add(new ComponentDepth(component.Id, depth, depth + component.Length));
            depth += component.Length;
        }

        return result;
    }

    /// <summary>Where the string ends (its setting depth). Null until it has a component.</summary>
    public decimal? BottomDepth => _components.Count == 0 ? null : TopDepth + _components.Sum(x => x.Length);

    private List<StringComponent> Ordered() => _components.OrderBy(x => x.Sequence).ToList();

    private static void Renumber(List<StringComponent> ordered)
    {
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].Sequence = i + 1;
        }
    }
}
