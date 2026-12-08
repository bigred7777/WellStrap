using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Lists;

/// <summary>Something that can be part of a string: a joint of casing, a packer, a pump.</summary>
public class ComponentType : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>Casing, Tubing or Rods. A liner string uses the casing types.</summary>
    public StringKind Kind { get; private set; }

    /// <summary>True for the pipe or rod that makes up most of a string.</summary>
    public bool IsMainPipe { get; set; }

    /// <summary>How the schematic draws it.</summary>
    public ComponentSymbol Symbol { get; set; }

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    protected ComponentType()
    {
    }

    public ComponentType(Guid id, string name, StringKind kind, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        SetName(name);
        SetKind(kind);
        IsActive = true;
    }

    public void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), ListConsts.MaxNameLength).Trim();
    }

    public void SetKind(StringKind kind)
    {
        if (kind == StringKind.Liner || !Enum.IsDefined(kind))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Lists.KindNotAllowed);
        }

        Kind = kind;
    }

    /// <summary>The component kind a string of the given kind takes.</summary>
    public static StringKind KindFor(StringKind stringKind) =>
        stringKind == StringKind.Liner ? StringKind.Casing : stringKind;
}
