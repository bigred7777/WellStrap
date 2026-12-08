using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>A well on a lease. It always has at least one wellbore.</summary>
public class Well : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    private readonly List<Wellbore> _wellbores = new();

    public Guid? TenantId { get; private set; }

    public Guid LeaseId { get; private set; }

    public string WellNumber { get; private set; } = null!;

    public string? OfficialWellNumber { get; set; }

    /// <summary>Digits only: 10, 12 or 14 of them.</summary>
    public string? ApiNumber { get; private set; }

    /// <summary>The first 10 digits of the API number, which identify the well. Unique within the tenant.</summary>
    public string? ApiWellPart { get; private set; }

    /// <summary>Two-letter abbreviation, upper case.</summary>
    public string? State { get; private set; }

    public string? County { get; set; }

    public string? CompanyWellId { get; set; }

    public string? RegulatoryId { get; set; }

    public string? AuxId1 { get; set; }

    public string? AuxId2 { get; set; }

    public Guid? WellGroupId { get; set; }

    public string? Comments { get; set; }

    public IReadOnlyCollection<Wellbore> Wellbores => _wellbores;

    protected Well()
    {
    }

    /// <summary>Use <see cref="WellManager"/>, which checks the lease and uniqueness.</summary>
    internal Well(Guid id, Guid wellboreId, Guid leaseId, string wellNumber, string? apiNumber, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        LeaseId = leaseId;
        SetWellNumber(wellNumber);
        SetApiNumber(apiNumber);
        AddWellbore(wellboreId);
    }

    internal void SetWellNumber(string wellNumber)
    {
        WellNumber = Check.NotNullOrWhiteSpace(wellNumber, nameof(wellNumber), WellConsts.MaxWellNumberLength).Trim();
    }

    internal void MoveTo(Guid leaseId)
    {
        LeaseId = leaseId;
    }

    internal void SetApiNumber(string? apiNumber)
    {
        ApiNumber = Wells.ApiNumber.Normalize(apiNumber);
        ApiWellPart = ApiNumber == null ? null : Wells.ApiNumber.WellPart(ApiNumber);
    }

    public void SetState(string? state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            State = null;
            return;
        }

        var value = state.Trim().ToUpperInvariant();
        if (value.Length != 2 || !value.All(char.IsAsciiLetterUpper))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wells.InvalidState);
        }

        State = value;
    }

    public Wellbore AddWellbore(Guid id)
    {
        var number = _wellbores.Count == 0 ? 1 : _wellbores.Max(x => x.Number) + 1;
        var wellbore = new Wellbore(id, Id, number, TenantId);
        _wellbores.Add(wellbore);
        return wellbore;
    }

    public Wellbore GetWellbore(Guid wellboreId)
    {
        return _wellbores.FirstOrDefault(x => x.Id == wellboreId)
               ?? throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(Wellbore), wellboreId);
    }

    /// <summary>Says which wellbore of this well another was sidetracked from, or clears it with null.</summary>
    public void SetWellboreParent(Guid wellboreId, Guid? parentWellboreId)
    {
        var wellbore = GetWellbore(wellboreId);
        if (parentWellboreId == null)
        {
            wellbore.ParentWellboreId = null;
            return;
        }

        if (parentWellboreId == wellboreId)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wellbores.ParentIsItself);
        }

        var parent = _wellbores.FirstOrDefault(x => x.Id == parentWellboreId)
                     ?? throw new BusinessException(WellStrapDomainErrorCodes.Wellbores.ParentNotInThisWell);

        // Walk up from the proposed parent; arriving back at this wellbore would close a loop.
        var seen = new HashSet<Guid> { wellboreId };
        for (var current = parent; current != null; current = _wellbores.FirstOrDefault(x => x.Id == current.ParentWellboreId))
        {
            if (!seen.Add(current.Id))
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Wellbores.ParentLoop);
            }
        }

        wellbore.ParentWellboreId = parentWellboreId;
    }

    public void RemoveWellbore(Guid wellboreId)
    {
        var wellbore = GetWellbore(wellboreId);
        if (_wellbores.Any(x => x.ParentWellboreId == wellboreId))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wellbores.HasSidetracks);
        }

        if (_wellbores.Count == 1)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Wells.LastWellbore);
        }

        _wellbores.Remove(wellbore);
    }
}
