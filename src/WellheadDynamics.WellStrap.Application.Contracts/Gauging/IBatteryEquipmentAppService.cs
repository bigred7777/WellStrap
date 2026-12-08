using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>The tanks, strap tables and meters of a battery. Every change answers with the battery as it now is.</summary>
public interface IBatteryEquipmentAppService : IApplicationService
{
    Task<BatteryEquipmentDto> GetAsync(Guid id);

    Task<BatteryEquipmentDto> CreateTankAsync(Guid id, SaveTankDto input);

    Task<BatteryEquipmentDto> UpdateTankAsync(Guid id, Guid tankId, SaveTankDto input);

    Task<BatteryEquipmentDto> DeleteTankAsync(Guid id, Guid tankId);

    /// <summary>Saves the tank's table for the given date, replacing one already in force from that date.</summary>
    Task<BatteryEquipmentDto> SaveStrapTableAsync(Guid id, Guid tankId, SaveStrapTableDto input);

    Task<BatteryEquipmentDto> DeleteStrapTableAsync(Guid id, Guid strapTableId);

    Task<BatteryEquipmentDto> CreateMeterAsync(Guid id, SaveMeterDto input);

    Task<BatteryEquipmentDto> UpdateMeterAsync(Guid id, Guid meterId, SaveMeterDto input);

    Task<BatteryEquipmentDto> DeleteMeterAsync(Guid id, Guid meterId);
}
