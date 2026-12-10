using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Partners;

public class PartnerDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public string? Contact { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }

    /// <summary>How many wells the partner is in, of those the caller may see.</summary>
    public int WellCount { get; set; }
}

public class SavePartnerDto
{
    [Required]
    [StringLength(PartnerConsts.MaxNameLength)]
    public string Name { get; set; } = null!;

    [StringLength(PartnerConsts.MaxContactLength)]
    public string? Contact { get; set; }

    [StringLength(PartnerConsts.MaxPhoneLength)]
    public string? Phone { get; set; }

    [StringLength(PartnerConsts.MaxEmailLength)]
    public string? Email { get; set; }

    [StringLength(PartnerConsts.MaxAddressLength)]
    public string? Address { get; set; }

    [StringLength(PartnerConsts.MaxNotesLength)]
    public string? Notes { get; set; }

    public bool IsActive { get; set; } = true;
}

/// <summary>The partners in one well, largest interest first, with what their interests add up to.</summary>
public class WellPartnersDto
{
    public List<WellPartnerDto> Items { get; set; } = new();

    /// <summary>The sum of the interests that have been entered, as a fraction. Null when none has.</summary>
    public decimal? TotalWorkingInterest { get; set; }

    /// <summary>True when the interests add up to more than the whole well: something is mistyped. It is a warning, not a refusal.</summary>
    public bool IsOver { get; set; }
}

public class WellPartnerDto : EntityDto<Guid>
{
    public Guid PartnerId { get; set; }
    public string PartnerName { get; set; } = null!;
    public bool PartnerIsActive { get; set; }

    /// <summary>A fraction from 0 to 1.</summary>
    public decimal? WorkingInterest { get; set; }

    public string? Comment { get; set; }
}

public class SaveWellPartnerDto
{
    public Guid PartnerId { get; set; }

    /// <summary>A fraction from 0 to 1; anything else is refused in words by the rule itself.</summary>
    public decimal? WorkingInterest { get; set; }

    [StringLength(PartnerConsts.MaxCommentLength)]
    public string? Comment { get; set; }
}

/// <summary>The tenant's partners, and the partners in a well.</summary>
public interface IPartnersAppService : IApplicationService
{
    Task<ListResultDto<PartnerDto>> GetListAsync(bool includeInactive = false);
    Task<PartnerDto> CreateAsync(SavePartnerDto input);
    Task<PartnerDto> UpdateAsync(Guid id, SavePartnerDto input);
    Task DeleteAsync(Guid id);

    /// <summary>The id is the well's, here and below.</summary>
    Task<WellPartnersDto> GetForWellAsync(Guid id);

    Task<WellPartnersDto> AddToWellAsync(Guid id, SaveWellPartnerDto input);
    Task<WellPartnersDto> UpdateInWellAsync(Guid id, Guid wellPartnerId, SaveWellPartnerDto input);
    Task<WellPartnersDto> RemoveFromWellAsync(Guid id, Guid wellPartnerId);
}
