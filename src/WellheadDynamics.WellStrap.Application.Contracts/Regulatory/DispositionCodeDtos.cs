using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Regulatory;

public class DispositionCodeDto : EntityDto<Guid>
{
    public DispositionProduct Product { get; set; }
    public string Code { get; set; } = null!;
    public string Name { get; set; } = null!;
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }
    public bool TakesDirectEntry { get; set; }

    /// <summary>A meter type or a run ticket disposition has it; it cannot be deleted.</summary>
    public bool InUse { get; set; }
}

public class SaveDispositionCodeDto
{
    /// <summary>Read when a code is added; a code keeps its product afterwards.</summary>
    [Required]
    [EnumDataType(typeof(DispositionProduct))]
    public DispositionProduct Product { get; set; }

    [Required]
    [StringLength(RegulatoryConsts.MaxCodeLength)]
    public string Code { get; set; } = null!;

    [Required]
    [StringLength(RegulatoryConsts.MaxCodeNameLength)]
    public string Name { get; set; } = null!;

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
    public bool TakesDirectEntry { get; set; }
}

/// <summary>The tenant's disposition codes, oil first, in their own order.</summary>
public interface IDispositionCodesAppService : IApplicationService
{
    Task<ListResultDto<DispositionCodeDto>> GetListAsync();
    Task<DispositionCodeDto> CreateAsync(SaveDispositionCodeDto input);
    Task<DispositionCodeDto> UpdateAsync(Guid id, SaveDispositionCodeDto input);
    Task DeleteAsync(Guid id);
}
