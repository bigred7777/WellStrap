using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>Daily gauging: the battery list for a day, and the entry sheet of one battery and day.</summary>
public interface IGaugingAppService : IApplicationService
{
    /// <summary>The active batteries for a day, by route and then name.</summary>
    Task<ListResultDto<BatteryDayDto>> GetBatteriesAsync(GetGaugingBatteriesInput input);

    Task<SheetDto> GetSheetAsync(Guid id, GetSheetInput input);

    /// <summary>Saves everything that changed on a sheet, or nothing. Answers with the sheet as it now is.</summary>
    Task<SheetDto> SaveSheetAsync(Guid id, SaveSheetDto input);

    /// <summary>Sets, moves or clears the date through which the battery's entries are closed.</summary>
    Task<ClosingDto> CloseAsync(Guid id, CloseDto input);

    /// <summary>Works out the battery's stored daily volumes again from its entries, leaving closed days alone.</summary>
    Task<RecalculateResultDto> RecalculateAsync(Guid id);
}
