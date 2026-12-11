using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Regulatory;
using WellheadDynamics.WellStrap.Tenancy.Production;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Tenancy.Regulatory;

/// <summary>
/// Two wells on one battery over the first five days of last month. Well 1 tests 30 oil and 60 gas,
/// well 2 a third of that, so they share three to one. The battery has a tank of 2 bbl an inch holding
/// 200 bbl the day before the month and 280 at the end of the fifth, a load of 120 bbl hauled on the
/// third, an oil sales meter passing 10 bbl a day, a gas sales meter passing 100 MCF a day, and 20 MCF
/// typed in directly on the first. So the month is 250 bbl made, 170 gone, and 520 MCF made and gone.
/// The meter type "Sales" is Pipeline for oil and Transmission line for gas; the ticket disposition
/// "Sale" is Truck; the lease is L-100 in district 08.
/// </summary>
public abstract class RegulatoryTestBase : NetTestBase
{
    protected IRegulatoryAppService Regulatory => GetRequiredService<IRegulatoryAppService>();
    protected IDispositionCodesAppService Codes => GetRequiredService<IDispositionCodesAppService>();
    protected IListsAppService Lists => GetRequiredService<IListsAppService>();

    /// <summary>A day of last month; 0 is the day before it.</summary>
    protected static DateOnly D(int day) => LastMonth(1).AddDays(day - 1);

    protected static GetRegulatoryMonthDto Ask(Guid? operatorId = null) => new() { Year = D(1).Year, Month = D(1).Month, OperatorId = operatorId };

    protected Task<RegulatoryMonthDto> MonthAsync(Guid? operatorId = null) => Regulatory.GetMonthAsync(Ask(operatorId));

    protected async Task<string[]> FileAsync()
    {
        var file = await Regulatory.GetFileAsync(Ask());
        using var reader = new StreamReader(file.GetStream());
        return (await reader.ReadToEndAsync()).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
    }

    protected record Reg(
        Basics B, Well One, Completion C1, Well Two, Completion C2, Guid Tank, Guid OilMeter, Guid GasMeter, Guid SalesType, Guid Sale);

    protected async Task<DispositionCodeDto> CodeAsync(DispositionProduct product, string name) =>
        (await Codes.GetListAsync()).Items.Single(x => x.Product == product && x.Name == name);

    /// <summary>The wells, the equipment and the codes, with nothing entered yet.</summary>
    protected async Task<Reg> SetUpAsync(string leaseName = "Arroyo State")
    {
        var b = await SeedBasicsAsync();
        var leases = GetRequiredService<ILeasesAppService>();
        await leases.UpdateAsync(b.LeaseId, new SaveLeaseDto { OperatorId = b.OperatorId, Name = leaseName, RegulatoryId = "L-100", RegulatoryDistrict = "08" });
        var (one, c1) = await AddWellAsync(b, "1");
        var (two, c2) = await AddWellAsync(b, "2", b.ActiveValues with { RouteId = b.Route2Id, ForemanId = b.Foreman2Id });

        var pipeline = await CodeAsync(DispositionProduct.Oil, "Pipeline");
        var truck = await CodeAsync(DispositionProduct.Oil, "Truck");
        var line = await CodeAsync(DispositionProduct.Gas, "Transmission line");
        var sales = await Lists.CreateItemAsync(new SaveListItemDto
        {
            Kind = ListKind.MeterType, Name = "Sales", OilDispositionCodeId = pipeline.Id, GasDispositionCodeId = line.Id
        });
        var sale = (await Lists.GetItemsAsync(ListKind.RunTicketDisposition)).Items.Single(x => x.Name == "Sale");
        await Lists.UpdateItemAsync(sale.Id, new SaveListItemDto { Kind = sale.Kind, Name = sale.Name, SortOrder = sale.SortOrder, OilDispositionCodeId = truck.Id });

        var tank = (await AddTankAsync(b.BatteryId, "Tank 1", barrelsPerInch: 2)).Id;
        var oilMeter = await MeterAsync(b.BatteryId, "Oil sales", MeterProduct.Oil, MeterCounts.Counted, sales.Id);
        var gasMeter = await MeterAsync(b.BatteryId, "Gas sales", MeterProduct.Gas, MeterCounts.Counted, sales.Id);
        await TestAsync(c1, Ago(D(0)), 30, gas: 60);
        await TestAsync(c2, Ago(D(0)), 10, gas: 20);
        return new Reg(b, one, c1, two, c2, tank, oilMeter, gasMeter, sales.Id, sale.Id);
    }

    protected async Task<Guid> MeterAsync(Guid batteryId, string name, MeterProduct product, MeterCounts counts, Guid? typeId)
    {
        var result = await Equipment.CreateMeterAsync(batteryId, new SaveMeterDto { Name = name, Product = product, Counts = counts, MeterTypeId = typeId });
        return result.Meters.Single(x => x.Name == name).Id;
    }

    /// <summary>The five days' entries.</summary>
    protected async Task EnterAsync(Reg s)
    {
        var heights = new[] { 100, 120, 140, 100, 120, 140 };
        for (var day = 0; day <= 5; day++)
        {
            await GaugeOnAsync(s.Tank, D(day), heights[day]);
            await ReadOnAsync(s.OilMeter, D(day), 1000 + (10 * day));
            await ReadOnAsync(s.GasMeter, D(day), 5000 + (100 * day));
        }

        await TicketOnAsync(s.Tank, D(3), new TicketValues("T-1", Barrels: 120, DispositionId: s.Sale));
        await DirectOnAsync(s.B.BatteryId, D(1), 0, 0, 20);
    }

    protected async Task<Reg> SeedRegAsync()
    {
        var s = await SetUpAsync();
        await EnterAsync(s);
        return s;
    }

    /// <summary>Gives well 1 the ID W-1 and well 2's completion the ID C-2, so each is its own line.</summary>
    protected async Task OwnIdsAsync(Reg s)
    {
        s.One.RegulatoryId = "W-1";
        await GetRequiredService<IRepository<Well, Guid>>().UpdateAsync(s.One, autoSave: true);
        s.C2.RegulatoryId = "C-2";
        await GetRequiredService<IRepository<Completion, Guid>>().UpdateAsync(s.C2, autoSave: true);
    }

    protected static (decimal Opening, decimal Made, decimal Gone, decimal NoCode, decimal Closing, decimal Gas, decimal GasGone, decimal GasNoCode) Figures(RegulatoryLineDto x) =>
        (x.OilOpening, x.OilProduction, x.OilDispositions, x.OilNoCode, x.OilClosing, x.GasProduction, x.GasDispositions, x.GasNoCode);
}
