using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Regulatory;

/// <summary>
/// Where oil or gas went, as the monthly statement names it. A tenant's own list: meter types and
/// run ticket dispositions are given a code, and one code for each product takes direct entry.
/// </summary>
public class DispositionCode : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    /// <summary>Oil or gas. A code keeps its product for good.</summary>
    public DispositionProduct Product { get; private set; }

    public string Code { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }

    /// <summary>Oil or gas entered straight on a battery day is reported under this code. One active code for a product at most.</summary>
    public bool TakesDirectEntry { get; set; }

    protected DispositionCode()
    {
    }

    public DispositionCode(Guid id, DispositionProduct product, string code, string name, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        Product = product;
        IsActive = true;
        Set(code, name);
    }

    public void Set(string code, string name)
    {
        Code = Check.NotNullOrWhiteSpace(code?.Trim(), nameof(code), RegulatoryConsts.MaxCodeLength);
        Name = Check.NotNullOrWhiteSpace(name?.Trim(), nameof(name), RegulatoryConsts.MaxCodeNameLength);
    }
}
