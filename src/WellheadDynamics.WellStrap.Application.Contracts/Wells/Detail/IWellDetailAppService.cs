using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>
/// What is in the ground for a well. Every method takes the well's id first, and every change
/// answers with the well's whole detail as it then stands.
/// </summary>
public interface IWellDetailAppService : IApplicationService
{
    /// <summary>All records, with flags saying what was in the hole on <paramref name="asOf"/> (today when left out).</summary>
    Task<WellDetailDto> GetAsync(Guid id, DateOnly? asOf = null);

    Task<WellDetailDto> RunStringAsync(Guid id, RunStringDto input);
    Task<WellDetailDto> UpdateStringAsync(Guid id, Guid stringId, UpdateStringDto input);
    Task<WellDetailDto> PullStringAsync(Guid id, Guid stringId, PullStringDto input);
    Task<WellDetailDto> DeleteStringAsync(Guid id, Guid stringId);
    Task<WellDetailDto> AddComponentAsync(Guid id, Guid stringId, SaveComponentDto input);
    Task<WellDetailDto> UpdateComponentAsync(Guid id, Guid stringId, Guid componentId, SaveComponentDto input);
    Task<WellDetailDto> MoveComponentAsync(Guid id, Guid stringId, Guid componentId, MoveComponentDto input);
    Task<WellDetailDto> DeleteComponentAsync(Guid id, Guid stringId, Guid componentId);

    Task<WellDetailDto> AddHoleSectionAsync(Guid id, SaveHoleSectionDto input);
    Task<WellDetailDto> UpdateHoleSectionAsync(Guid id, Guid holeSectionId, SaveHoleSectionDto input);
    Task<WellDetailDto> DeleteHoleSectionAsync(Guid id, Guid holeSectionId);

    Task<WellDetailDto> AddCementJobAsync(Guid id, SaveCementJobDto input);
    Task<WellDetailDto> UpdateCementJobAsync(Guid id, Guid cementJobId, SaveCementJobDto input);
    Task<WellDetailDto> DeleteCementJobAsync(Guid id, Guid cementJobId);

    Task<WellDetailDto> AddPerforationAsync(Guid id, SavePerforationDto input);
    Task<WellDetailDto> UpdatePerforationAsync(Guid id, Guid perforationId, SavePerforationDto input);
    Task<WellDetailDto> DeletePerforationAsync(Guid id, Guid perforationId);

    Task<WellDetailDto> AddPlugAsync(Guid id, SavePlugDto input);
    Task<WellDetailDto> UpdatePlugAsync(Guid id, Guid plugId, SavePlugDto input);
    Task<WellDetailDto> DeletePlugAsync(Guid id, Guid plugId);

    Task<WellDetailDto> AddFormationTopAsync(Guid id, SaveFormationTopDto input);
    Task<WellDetailDto> UpdateFormationTopAsync(Guid id, Guid formationTopId, SaveFormationTopDto input);
    Task<WellDetailDto> DeleteFormationTopAsync(Guid id, Guid formationTopId);

    Task<WellDetailDto> AddFluidLevelAsync(Guid id, SaveFluidLevelDto input);
    Task<WellDetailDto> UpdateFluidLevelAsync(Guid id, Guid fluidLevelId, SaveFluidLevelDto input);
    Task<WellDetailDto> DeleteFluidLevelAsync(Guid id, Guid fluidLevelId);

    // Directional surveys

    Task<SurveyDetailDto> GetSurveyAsync(Guid id, Guid surveyId);
    Task<WellDetailDto> AddSurveyAsync(Guid id, SaveSurveyDto input);
    Task<WellDetailDto> UpdateSurveyAsync(Guid id, Guid surveyId, SaveSurveyDto input);
    Task<WellDetailDto> SaveSurveyStationsAsync(Guid id, Guid surveyId, SaveStationsDto input);
    Task<WellDetailDto> MakeSurveyDefinitiveAsync(Guid id, Guid surveyId);
    Task<WellDetailDto> DeleteSurveyAsync(Guid id, Guid surveyId);
}
