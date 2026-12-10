using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Reports.Injection;

/// <summary>
/// Reports on what went into injection wells. Volumes are the stored daily ones, never worked out
/// again here, and a day belongs where the well was on that day.
/// </summary>
public abstract class InjectionReport : Report
{
    public override ReportGroup Group => ReportGroup.Injection;
    public override string DataPermission => WellStrapPermissions.Gauging.Default;
    public override string? GroupLabel => "Lease";

    protected static string Product(InjectionProduct product) => product switch
    {
        InjectionProduct.Water => "Water",
        InjectionProduct.Gas => "Gas",
        InjectionProduct.CarbonDioxide => "CO2",
        _ => "Other"
    };

    /// <summary>Gas and CO2 are measured in MCF; water and anything else in barrels.</summary>
    protected static bool IsGas(InjectionProduct product) => product is InjectionProduct.Gas or InjectionProduct.CarbonDioxide;

    protected static string Short(CompletionInfo completion) =>
        completion.OnlyOne ? completion.Well.Well.WellNumber : $"{completion.Well.Well.WellNumber} · {completion.Label}";

    protected static async Task<List<InjectionDailyVolume>> VolumesAsync(ReportContext context)
    {
        var ids = context.World.Completions.Keys.ToList();
        var (from, to) = (context.From, context.To);
        return (await context.World.ListAsync<InjectionDailyVolume>(x => ids.Contains(x.CompletionId) && x.Date >= from && x.Date <= to))
            .Where(x => context.Includes(x.CompletionId, x.Date)).ToList();
    }

    protected static async Task<Dictionary<(Guid, InjectionProduct, DateOnly), InjectionReading>> ReadingsAsync(ReportContext context)
    {
        var ids = context.World.Completions.Keys.ToList();
        var (from, to) = (context.From, context.To);
        return (await context.World.ListAsync<InjectionReading>(x => ids.Contains(x.CompletionId) && x.Date >= from && x.Date <= to))
            .ToDictionary(x => (x.CompletionId, x.Product, x.Date));
    }
}

/// <summary>Each injection day: the volume, and the reading, adjustment and pressures when the meter was read.</summary>
public class InjectionDailyReport : InjectionReport
{
    public override string Key => "injection-daily";
    public override string Title => "Injection, daily";
    public override string Description => "Readings, adjustment, volume and pressures per well and product per day.";
    public override ReportDates Dates => ReportDates.Range;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("well", "Well"), new("product", "Product"), new("reading", "Reading", ColumnType.Number, 2),
        new("adjustment", "Adjustment", ColumnType.Number, 2), new("volume", "Volume (bbl; MCF for gas and CO2)", ColumnType.Number, 2),
        new("tubing", "Tubing (psi)", ColumnType.Integer), new("casing", "Casing (psi)", ColumnType.Integer), new("comments", "Comments")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var readings = await ReadingsAsync(context);
        return (await VolumesAsync(context)).Select(x => (Day: x, Completion: context.World.Completions[x.CompletionId]))
            .OrderBy(x => x.Completion.Well.Lease.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Day.Date)
            .ThenBy(x => x.Completion.Well.Well.WellNumber, WellNumberOrder.Instance).ThenBy(x => x.Completion.Completion.Number).ThenBy(x => x.Day.Product)
            .Select(x =>
            {
                var reading = readings.GetValueOrDefault((x.Day.CompletionId, x.Day.Product, x.Day.Date));
                return new ReportRow(
                    new object?[]
                    {
                        x.Day.Date, Short(x.Completion), Product(x.Day.Product), reading?.Reading, reading?.Adjustment, x.Day.Volume, reading?.TubingPressure,
                        reading?.CasingPressure, reading?.Comments
                    },
                    WellId: x.Completion.Well.Id, Group: x.Completion.Well.Lease.Name, Note: x.Day.IsEstimated ? "est." : null);
            }).ToList();
    }
}

/// <summary>Each well and product's month: what went in, on how many days it was read, and the tubing pressure range.</summary>
public class InjectionMonthlyReport : InjectionReport
{
    private const string ByLease = "lease";
    private const string ByBattery = "battery";

    public override string Key => "injection-monthly";
    public override string Title => "Injection, monthly";
    public override string Description => "Volume, days read and pressure range per well and product per month.";
    public override ReportDates Dates => ReportDates.MonthRange;
    public override string OptionLabel => "Subtotal by";

    public override IReadOnlyList<(string Value, string Label)> Options { get; } = new[] { (ByLease, "By lease"), (ByBattery, "By battery") };

    // Barrels and MCF each have a column of their own so that a subtotal never adds one to the other.
    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("month", "Month", ColumnType.Month), new("well", "Well"), new("product", "Product"), new("barrels", "Volume (bbl)", ColumnType.Number, 2, Total: true),
        new("mcf", "Volume (MCF)", ColumnType.Number, 2, Total: true), new("daysRead", "Days read", ColumnType.Integer),
        new("lowTubing", "Lowest tubing (psi)", ColumnType.Integer), new("highTubing", "Highest tubing (psi)", ColumnType.Integer)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var byBattery = context.Option == ByBattery;
        context.GroupLabel = byBattery ? "Battery" : "Lease";
        var readings = await ReadingsAsync(context);

        // Under a battery, a day goes to the battery the well was on that day: a well that moved has a line under each.
        string Heading(CompletionInfo completion, DateOnly date) => byBattery
            ? context.World.Name(completion.On(date)?.BatteryId) ?? "No battery"
            : completion.Well.Lease.Name;

        return (await VolumesAsync(context)).Select(x => (Day: x, Completion: context.World.Completions[x.CompletionId]))
            .GroupBy(x => (Heading: Heading(x.Completion, x.Day.Date), Month: ReportDatesRule.MonthStart(x.Day.Date), x.Day.CompletionId, x.Day.Product))
            .Select(x => (x.Key, x.First().Completion, Days: x.Select(d => d.Day).ToList()))
            .OrderBy(x => x.Key.Heading, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Key.Month).ThenBy(x => x.Completion.Well.Lease.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Completion.Well.Well.WellNumber, WellNumberOrder.Instance).ThenBy(x => x.Completion.Completion.Number).ThenBy(x => x.Key.Product)
            .Select(x =>
            {
                var read = x.Days.Select(d => readings.GetValueOrDefault((d.CompletionId, d.Product, d.Date))).Where(r => r != null).Select(r => r!).ToList();
                var pressures = read.Where(r => r.TubingPressure != null).Select(r => r.TubingPressure!.Value).ToList();
                var volume = x.Days.Sum(d => d.Volume);
                var gas = IsGas(x.Key.Product);
                return new ReportRow(
                    new object?[]
                    {
                        x.Key.Month, byBattery ? x.Completion.Name : Short(x.Completion), Product(x.Key.Product), gas ? null : volume, gas ? volume : null, read.Count,
                        pressures.Count == 0 ? null : pressures.Min(), pressures.Count == 0 ? null : pressures.Max()
                    },
                    WellId: x.Completion.Well.Id, Group: x.Key.Heading);
            }).ToList();
    }
}
