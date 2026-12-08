using System;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Gauging;

namespace WellheadDynamics.WellStrap.Tenancy.Gauging;

/// <summary>Adds tanks and meters to the batteries the well tests start from.</summary>
public abstract class GaugingTestBase : WellsTestBase
{
    protected IBatteryEquipmentAppService Equipment => GetRequiredService<IBatteryEquipmentAppService>();

    protected async Task<TankDto> AddTankAsync(
        Guid batteryId, string name, TankProduct product = TankProduct.Oil, decimal barrelsPerInch = 1.67m)
    {
        var result = await Equipment.CreateTankAsync(batteryId, new SaveTankDto
        {
            Name = name, Product = product, BarrelsPerInch = barrelsPerInch, NominalCapacity = 500
        });
        return result.Tanks.Single(x => x.Name == name);
    }

    protected async Task<MeterDto> AddMeterAsync(
        Guid batteryId, string name, MeterProduct product = MeterProduct.Gas, MeterCounts counts = MeterCounts.Counted)
    {
        var result = await Equipment.CreateMeterAsync(batteryId, new SaveMeterDto { Name = name, Product = product, Counts = counts });
        return result.Meters.Single(x => x.Name == name);
    }
}
