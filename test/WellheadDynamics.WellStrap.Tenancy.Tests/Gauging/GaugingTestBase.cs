using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Operators;

namespace WellheadDynamics.WellStrap.Tenancy.Gauging;

/// <summary>Adds tanks and meters to the batteries the well tests start from.</summary>
public abstract class GaugingTestBase : WellsTestBase
{
    protected IBatteryEquipmentAppService Equipment => GetRequiredService<IBatteryEquipmentAppService>();

    protected EntryManager Entries => GetRequiredService<EntryManager>();

    protected static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>A day counted back from today, so no test date is ever in the future.</summary>
    protected static DateOnly Day(int daysAgo) => Today.AddDays(-daysAgo);

    protected Task<Battery> BatteryAsync(Guid id) => GetRequiredService<IRepository<Battery, Guid>>().GetAsync(id);

    protected Task<Tank> TankAsync(Guid id) => GetRequiredService<IRepository<Tank, Guid>>().GetAsync(id);

    protected Task<Meter> MeterAsync(Guid id) => GetRequiredService<IRepository<Meter, Guid>>().GetAsync(id);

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
