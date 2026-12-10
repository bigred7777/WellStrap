using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Partners;

/// <summary>A company or person that owns a share of some of the tenant's wells. A list of whom to call; not an owner ledger.</summary>
public class Partner : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public string Name { get; private set; } = null!;

    /// <summary>The person to ask for.</summary>
    public string? Contact { get; private set; }

    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? Address { get; private set; }
    public string? Notes { get; private set; }

    /// <summary>An inactive partner stays in the wells it is in and is not offered for others.</summary>
    public bool IsActive { get; set; }

    protected Partner()
    {
    }

    public Partner(Guid id, string name, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        IsActive = true;
        Name = Check.NotNullOrWhiteSpace(name?.Trim(), nameof(name), PartnerConsts.MaxNameLength);
    }

    public void Set(string name, string? contact, string? phone, string? email, string? address, string? notes)
    {
        Name = Check.NotNullOrWhiteSpace(name?.Trim(), nameof(name), PartnerConsts.MaxNameLength);
        Contact = Text(contact, nameof(contact), PartnerConsts.MaxContactLength);
        Phone = Text(phone, nameof(phone), PartnerConsts.MaxPhoneLength);
        Email = Text(email, nameof(email), PartnerConsts.MaxEmailLength);
        Address = Text(address, nameof(address), PartnerConsts.MaxAddressLength);
        Notes = Text(notes, nameof(notes), PartnerConsts.MaxNotesLength);
    }

    internal static string? Text(string? value, string name, int max) =>
        value.IsNullOrWhiteSpace() ? null : Check.Length(value!.Trim(), name, max);
}

/// <summary>
/// A partner's place in one well: optionally its working interest, and a note. Kept for knowing who is
/// in the well. Net volumes do not use it; they use the interests on the completion.
/// </summary>
public class WellPartner : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid WellId { get; private set; }
    public Guid PartnerId { get; private set; }

    /// <summary>A fraction from 0 to 1, when it has been entered.</summary>
    public decimal? WorkingInterest { get; private set; }

    public string? Comment { get; private set; }

    protected WellPartner()
    {
    }

    public WellPartner(Guid id, Guid wellId, Guid partnerId, decimal? workingInterest, string? comment, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        WellId = wellId;
        PartnerId = partnerId;
        Set(workingInterest, comment);
    }

    public void Set(decimal? workingInterest, string? comment)
    {
        if (workingInterest is < 0 or > 1)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Partners.InterestOutOfRange);
        }

        WorkingInterest = workingInterest;
        Comment = Partner.Text(comment, nameof(comment), PartnerConsts.MaxCommentLength);
    }
}
