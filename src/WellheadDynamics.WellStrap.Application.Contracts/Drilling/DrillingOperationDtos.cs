using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Drilling;

public class DrillingOperationDto : EntityDto<Guid>
{
    public string Name { get; set; } = null!;
    public string? Code { get; set; }
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }

    /// <summary>On a time-log line, so it can be made inactive but not deleted.</summary>
    public bool InUse { get; set; }
}

public class SaveDrillingOperationDto
{
    [Required]
    [StringLength(DrillingConsts.MaxOperationNameLength)]
    public string Name { get; set; } = null!;

    [StringLength(DrillingConsts.MaxOperationCodeLength)]
    public string? Code { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

/// <summary>The list a time-log line's operation comes from. Anyone who can see wells may read it; keeping it needs Setup.</summary>
public interface IDrillingOperationsAppService : IApplicationService
{
    Task<ListResultDto<DrillingOperationDto>> GetListAsync();
    Task<DrillingOperationDto> CreateAsync(SaveDrillingOperationDto input);
    Task<DrillingOperationDto> UpdateAsync(Guid id, SaveDrillingOperationDto input);
    Task DeleteAsync(Guid id);
}
