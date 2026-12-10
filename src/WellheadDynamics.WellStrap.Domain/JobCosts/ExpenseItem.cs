using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.JobCosts;

/// <summary>What a cost was for: rig time, a pump, trucking. A tenant's own list, with its own accounting codes.</summary>
public class ExpenseItem : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>The operator's accounting code for the item, if it keeps one.</summary>
    public string? Code { get; private set; }

    /// <summary>An inactive item stays on the lines that have it and is not offered for new ones.</summary>
    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    /// <summary>How a drilling job groups this item's costs. Most items have none.</summary>
    public WellheadDynamics.WellStrap.Drilling.DrillingClass? DrillingClass { get; set; }

    protected ExpenseItem()
    {
    }

    public ExpenseItem(Guid id, string name, string? code, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        IsActive = true;
        Set(name, code);
    }

    public void Set(string name, string? code)
    {
        Name = Check.NotNullOrWhiteSpace(name?.Trim(), nameof(name), JobCostConsts.MaxNameLength);
        Code = code.IsNullOrWhiteSpace() ? null : Check.Length(code!.Trim(), nameof(code), JobCostConsts.MaxCodeLength);
    }
}

/// <summary>A company that is paid for work on a well. A short list of names and numbers; not a vendor ledger.</summary>
public class ServiceCompany : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? ShortName { get; private set; }

    /// <summary>The operator's number for the company in its own accounts.</summary>
    public string? VendorNumber { get; private set; }

    public string? Phone { get; private set; }
    public bool IsActive { get; set; }

    protected ServiceCompany()
    {
    }

    public ServiceCompany(Guid id, string name, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        IsActive = true;
        Set(name, null, null, null);
    }

    public void Set(string name, string? shortName, string? vendorNumber, string? phone)
    {
        Name = Check.NotNullOrWhiteSpace(name?.Trim(), nameof(name), JobCostConsts.MaxNameLength);
        ShortName = Short(shortName, nameof(shortName));
        VendorNumber = Short(vendorNumber, nameof(vendorNumber));
        Phone = Short(phone, nameof(phone));
    }

    private static string? Short(string? text, string name) =>
        text.IsNullOrWhiteSpace() ? null : Check.Length(text!.Trim(), name, JobCostConsts.MaxShortLength);
}
