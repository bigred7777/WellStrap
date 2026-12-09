using System;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;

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

    protected IGaugingAppService Gauging => GetRequiredService<IGaugingAppService>();

    protected Task<SheetDto> SheetAsync(Guid batteryId, int daysAgo) =>
        Gauging.GetSheetAsync(batteryId, new GetSheetInput { Date = Day(daysAgo) });

    /// <summary>Reads the sheet for its version, lets the test fill in what changed, and saves it.</summary>
    protected async Task<SheetDto> SaveAsync(Guid batteryId, int daysAgo, Action<SaveSheetDto> fill)
    {
        var input = new SaveSheetDto { Date = Day(daysAgo), Version = (await SheetAsync(batteryId, daysAgo)).Version };
        fill(input);
        return await Gauging.SaveSheetAsync(batteryId, input);
    }

    /// <summary>
    /// Runs one call the way a web request does: in its own unit of work, inside an audit scope that the
    /// pipeline owns. Called bare, an application service opens its own audit scope, and on the way out
    /// that scope saves whatever the unit of work still holds, even after a refusal; the other tests lean
    /// on that between calls. A request does not, so this is how to see what a refused call leaves behind.
    /// </summary>
    protected async Task AsARequestAsync(Guid tenantId, Func<Task> call)
    {
        using (GetRequiredService<Volo.Abp.Auditing.IAuditingManager>().BeginScope())
        {
            await InTenantAsync(tenantId, call);
        }
    }

    protected IWellTestsAppService TestsApp => GetRequiredService<IWellTestsAppService>();

    protected IInjectionAppService InjectionApp => GetRequiredService<IInjectionAppService>();

    /// <summary>Records a change of a completion's assignment from a date on, the way the well screen does.</summary>
    protected async Task ChangeAsync(Completion completion, int daysAgo, AssignmentValues values)
    {
        await GetRequiredService<CompletionManager>().RecordChangeAsync(completion, Day(daysAgo), values);
        await GetRequiredService<IRepository<Completion, Guid>>().UpdateAsync(completion, autoSave: true);
    }

    protected WellTestManager Tests => GetRequiredService<WellTestManager>();

    protected InjectionManager Injection => GetRequiredService<InjectionManager>();

    protected InjectionCalculator InjectionCalculator => GetRequiredService<InjectionCalculator>();

    /// <summary>A completion as the rules want it: with its assignments.</summary>
    protected Task<Completion> CompletionAsync(Guid id) => GetRequiredService<IRepository<Completion, Guid>>().GetAsync(id);

    /// <summary>An injection well on the first battery's lease, with no battery of its own.</summary>
    protected async Task<Completion> AddInjectorAsync(Basics b, string number) =>
        (await AddWellAsync(b, number, new AssignmentValues(b.Active, b.Injection, RouteId: b.RouteId))).completion;

    protected async Task CloseAsync(Guid batteryId, int daysAgo)
    {
        var battery = await BatteryAsync(batteryId);
        battery.ClosedThrough = Day(daysAgo);
        await GetRequiredService<IRepository<Battery, Guid>>().UpdateAsync(battery, autoSave: true);
    }

    /// <summary>Saves an injection reading the way a screen does: the entry, then the calculator.</summary>
    protected async Task InjectAsync(Completion completion, int daysAgo, decimal reading, decimal adjustment = 0, InjectionProduct product = InjectionProduct.Water)
    {
        await Injection.SetAsync(completion, product, Day(daysAgo), new InjectionValues(reading, adjustment), true);
        await InjectionCalculator.ChangedAsync(completion.Id, product, Day(daysAgo));
    }

    protected async Task UninjectAsync(Completion completion, int daysAgo, InjectionProduct product = InjectionProduct.Water)
    {
        await Injection.RemoveAsync(completion, product, Day(daysAgo), true);
        await InjectionCalculator.ChangedAsync(completion.Id, product, Day(daysAgo));
    }

    protected async Task<InjectionDailyVolume?> InjectedAsync(Completion completion, int daysAgo, InjectionProduct product = InjectionProduct.Water)
    {
        var date = Day(daysAgo);
        return await GetRequiredService<IRepository<InjectionDailyVolume, Guid>>()
            .FirstOrDefaultAsync(x => x.CompletionId == completion.Id && x.Product == product && x.Date == date);
    }

    protected GaugingCalculator Calculator => GetRequiredService<GaugingCalculator>();

    /// <summary>Saves a gauge the way the sheet does: the entry, then the calculator.</summary>
    protected async Task GaugeAsync(Guid tankId, int daysAgo, decimal height, decimal waterInOil = 0)
    {
        var tank = await TankAsync(tankId);
        await Entries.SetGaugeAsync(await BatteryAsync(tank.BatteryId), tank, Day(daysAgo), new GaugeValues(height, waterInOil), true);
        await Calculator.TankChangedAsync(tankId, Day(daysAgo));
    }

    protected async Task UngaugeAsync(Guid tankId, int daysAgo)
    {
        var tank = await TankAsync(tankId);
        await Entries.RemoveGaugeAsync(await BatteryAsync(tank.BatteryId), tank, Day(daysAgo), true);
        await Calculator.TankChangedAsync(tankId, Day(daysAgo));
    }

    protected async Task ReadAsync(Guid meterId, int daysAgo, decimal reading, decimal adjustment = 0)
    {
        var meter = await MeterAsync(meterId);
        await Entries.SetReadingAsync(await BatteryAsync(meter.BatteryId), meter, Day(daysAgo), new ReadingValues(reading, adjustment), true);
        await Calculator.MeterChangedAsync(meterId, Day(daysAgo));
    }

    protected async Task UnreadAsync(Guid meterId, int daysAgo)
    {
        var meter = await MeterAsync(meterId);
        await Entries.RemoveReadingAsync(await BatteryAsync(meter.BatteryId), meter, Day(daysAgo), true);
        await Calculator.MeterChangedAsync(meterId, Day(daysAgo));
    }

    protected async Task<RunTicket> TicketAsync(Guid tankId, int daysAgo, TicketValues values, Guid? ticketId = null)
    {
        var tank = await TankAsync(tankId);
        var ticket = await Entries.SetTicketAsync(await BatteryAsync(tank.BatteryId), tank, Day(daysAgo), ticketId, values, true);
        await Calculator.BatteryDayChangedAsync(tank.BatteryId, Day(daysAgo));
        return ticket;
    }

    protected async Task DirectAsync(Guid batteryId, int daysAgo, decimal oil, decimal water, decimal gas)
    {
        await Entries.SetDirectAsync(await BatteryAsync(batteryId), Day(daysAgo), new DirectValues(oil, water, gas), true);
        await Calculator.BatteryDayChangedAsync(batteryId, Day(daysAgo));
    }

    /// <summary>The stored production of a battery day, or null when the day has no row.</summary>
    protected async Task<BatteryDailyProduction?> ProductionAsync(Guid batteryId, int daysAgo)
    {
        var date = Day(daysAgo);
        return await GetRequiredService<IRepository<BatteryDailyProduction, Guid>>()
            .FirstOrDefaultAsync(x => x.BatteryId == batteryId && x.Date == date);
    }

    protected async Task<TankDailyVolume?> TankDayAsync(Guid tankId, int daysAgo)
    {
        var date = Day(daysAgo);
        return await GetRequiredService<IRepository<TankDailyVolume, Guid>>().FirstOrDefaultAsync(x => x.TankId == tankId && x.Date == date);
    }

    protected async Task<MeterDailyVolume?> MeterDayAsync(Guid meterId, int daysAgo)
    {
        var date = Day(daysAgo);
        return await GetRequiredService<IRepository<MeterDailyVolume, Guid>>().FirstOrDefaultAsync(x => x.MeterId == meterId && x.Date == date);
    }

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
