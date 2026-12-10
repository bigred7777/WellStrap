using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Production;

/// <summary>What a completion is expected to make per day, gross, over a period.</summary>
public class TargetDto : EntityDto<Guid>
{
    public Guid CompletionId { get; set; }
    public string CompletionName { get; set; } = null!;
    public DateOnly From { get; set; }

    /// <summary>The last day; null means until changed.</summary>
    public DateOnly? To { get; set; }

    public decimal? Oil { get; set; }
    public decimal? Water { get; set; }
    public decimal? Gas { get; set; }
    public string? Comment { get; set; }
}

public class SaveTargetDto
{
    public DateOnly From { get; set; }
    public DateOnly? To { get; set; }

    /// <summary>Barrels a day, 0 to 999,999.99. At least one of the three is given.</summary>
    public decimal? Oil { get; set; }

    public decimal? Water { get; set; }

    /// <summary>MCF a day.</summary>
    public decimal? Gas { get; set; }

    [StringLength(WellConsts.MaxCommentsLength)]
    public string? Comment { get; set; }
}

/// <summary>Production targets. Seeing them needs Wells and Production; changing them needs Edit wells as well.</summary>
public interface ITargetsAppService : IApplicationService
{
    /// <summary>Every target of the well's completions, newest first. The id is the well's.</summary>
    Task<ListResultDto<TargetDto>> GetForWellAsync(Guid id);

    /// <summary>Adds a target; an earlier one that runs into it ends the day before. The id is the completion's.</summary>
    Task<TargetDto> AddToCompletionAsync(Guid id, SaveTargetDto input);

    /// <summary>The id is the target's, here and below.</summary>
    Task<TargetDto> UpdateAsync(Guid id, SaveTargetDto input);

    Task DeleteAsync(Guid id);
}
