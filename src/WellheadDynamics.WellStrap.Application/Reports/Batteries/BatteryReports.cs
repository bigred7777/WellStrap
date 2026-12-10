using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Reports.Batteries;

/// <summary>
/// Reports on what the batteries made and hold. They read what gauging stored for each day and each
/// tank and meter; they work nothing out again, so they cannot disagree with the gauging pages.
/// </summary>
public abstract class BatteryReport : Report
{
    public override ReportGroup Group => ReportGroup.BatteryProduction;
    public override string DataPermission => WellStrapPermissions.Gauging.Default;
    public override ReportFilterSet Filters => ReportFilterSet.Batteries;
    public override string? GroupLabel => "Battery";

    protected static string Product(TankProduct product) => product switch { TankProduct.Oil => "Oil", TankProduct.Water => "Water", _ => "Other" };

    protected static string Product(MeterProduct product) => product switch
    {
        MeterProduct.Oil => "Oil", MeterProduct.Water => "Water", MeterProduct.Gas => "Gas", _ => "Other"
    };

    /// <summary>The report's batteries by name.</summary>
    protected static List<Battery> Batteries(ReportContext context) =>
        context.World.Batteries.Values.Where(x => context.BatteryIds.Contains(x.Id)).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();

    protected static async Task<List<BatteryDailyProduction>> ProductionAsync(ReportContext context, DateOnly from, DateOnly to)
    {
        var ids = context.BatteryIds.ToList();
        return await context.World.ListAsync<BatteryDailyProduction>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to);
    }

    protected static async Task<Dictionary<Guid, Tank>> TanksAsync(ReportContext context)
    {
        var ids = context.BatteryIds.ToList();
        return (await context.World.ListAsync<Tank>(x => ids.Contains(x.BatteryId))).ToDictionary(x => x.Id);
    }

    protected static async Task<Dictionary<Guid, Meter>> MetersAsync(ReportContext context)
    {
        var ids = context.BatteryIds.ToList();
        return (await context.World.ListAsync<Meter>(x => ids.Contains(x.BatteryId))).ToDictionary(x => x.Id);
    }

    /// <summary>Rows battery by battery in name order, each battery's rows in the order given.</summary>
    protected static IReadOnlyList<ReportRow> ByBattery<T>(ReportContext context, IEnumerable<T> items, Func<T, Guid> batteryOf, Func<T, object?[]> cells, Func<T, string?>? note = null)
    {
        var byBattery = items.ToLookup(batteryOf);
        return Batteries(context).SelectMany(battery => byBattery[battery.Id].Select(x => new ReportRow(cells(x), BatteryId: battery.Id, Group: battery.Name, Note: note?.Invoke(x)))).ToList();
    }
}

/// <summary>Each battery's oil, water and gas, day by day.</summary>
public class DailyProductionReport : BatteryReport
{
    public override string Key => "daily-production";
    public override string Title => "Daily production";
    public override string Description => "Each battery's oil, water and gas per day, with comments.";
    public override ReportDates Dates => ReportDates.Range;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("oil", "Oil (bbl)", ColumnType.Number, 2, Total: true), new("water", "Water (bbl)", ColumnType.Number, 2, Total: true),
        new("gas", "Gas (MCF)", ColumnType.Number, 2, Total: true), new("comments", "Comments")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.BatteryIds.ToList();
        var (from, to) = (context.From, context.To);
        var days = await ProductionAsync(context, from, to);

        // What was written against the day's entries, said once each.
        var comments = new List<(Guid BatteryId, DateOnly Date, string? Text)>();
        comments.AddRange((await context.World.ListAsync<TankGauge>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to)).Select(x => (x.BatteryId, x.Date, x.Comments)));
        comments.AddRange((await context.World.ListAsync<MeterReading>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to)).Select(x => (x.BatteryId, x.Date, x.Comments)));
        comments.AddRange((await context.World.ListAsync<DirectEntry>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to)).Select(x => (x.BatteryId, x.Date, x.Comments)));
        comments.AddRange((await context.World.ListAsync<RunTicket>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to)).Select(x => (x.BatteryId, x.Date, x.Comments)));
        var said = comments.Where(x => !x.Text.IsNullOrWhiteSpace()).ToLookup(x => (x.BatteryId, x.Date), x => x.Text!.Trim());

        return ByBattery(context, days.OrderBy(x => x.Date), x => x.BatteryId,
            x => new object?[] { x.Date, x.Oil, x.Water, x.Gas, string.Join("; ", said[(x.BatteryId, x.Date)].Distinct()).NullIfEmpty() },
            x => x.IsOilEstimated || x.IsWaterEstimated || x.IsGasEstimated ? "est." : null);
    }
}

/// <summary>One line per battery: what it made over the range and per day gauged.</summary>
public class ProductionSummaryReport : BatteryReport
{
    public override string Key => "production-summary";
    public override string Title => "Production summary";
    public override string Description => "Totals and daily averages per battery over a range.";
    public override ReportDates Dates => ReportDates.Range;
    public override string? GroupLabel => null;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("battery", "Battery"), new("days", "Days with production", ColumnType.Integer, Total: true), new("oil", "Oil (bbl)", ColumnType.Number, 2, Total: true),
        new("water", "Water (bbl)", ColumnType.Number, 2, Total: true), new("gas", "Gas (MCF)", ColumnType.Number, 2, Total: true),
        new("oilPerDay", "Oil per day", ColumnType.Number, 2), new("waterPerDay", "Water per day", ColumnType.Number, 2), new("gasPerDay", "Gas per day", ColumnType.Number, 2)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var days = (await ProductionAsync(context, context.From, context.To)).ToLookup(x => x.BatteryId);
        var rows = new List<ReportRow>();
        foreach (var battery in Batteries(context))
        {
            var mine = days[battery.Id].ToList();
            // A battery in use with nothing in the range is shown, so it is seen to have made nothing; one out of use is not.
            if (mine.Count == 0 && !battery.IsActive)
            {
                continue;
            }

            decimal? Per(decimal total) => mine.Count == 0 ? null : Math.Round(total / mine.Count, 2);
            var (oil, water, gas) = (mine.Sum(x => x.Oil), mine.Sum(x => x.Water), mine.Sum(x => x.Gas));
            rows.Add(new ReportRow(new object?[] { battery.Name, mine.Count, oil, water, gas, Per(oil), Per(water), Per(gas) }, BatteryId: battery.Id));
        }

        return rows;
    }
}

/// <summary>A day's production beside the average of the days before it.</summary>
public class ProductionAgainstAverageReport : BatteryReport
{
    public override string Key => "production-against-average";
    public override string Title => "Production against average";
    public override string Description => "A day beside the average of the days before it.";
    public override ReportDates Dates => ReportDates.Day;
    public override string? GroupLabel => null;
    public override string OptionLabel => "Compare with";

    public override IReadOnlyList<(string Value, string Label)> Options { get; } =
        new[] { ("7", "Against the 7 days before"), ("10", "Against the 10 days before"), ("30", "Against the 30 days before") };

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("battery", "Battery"), new("oil", "Oil (bbl)", ColumnType.Number, 2), new("oilAverage", "Average oil", ColumnType.Number, 2),
        new("oilDifference", "Oil difference", ColumnType.Number, 2), new("oilPercent", "Oil %", ColumnType.Number, 1),
        new("water", "Water (bbl)", ColumnType.Number, 2), new("waterAverage", "Average water", ColumnType.Number, 2), new("waterDifference", "Water difference", ColumnType.Number, 2),
        new("gas", "Gas (MCF)", ColumnType.Number, 2), new("gasAverage", "Average gas", ColumnType.Number, 2), new("gasDifference", "Gas difference", ColumnType.Number, 2)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var back = int.Parse(context.Option!, CultureInfo.InvariantCulture);
        var day = context.To;
        var days = (await ProductionAsync(context, day.AddDays(-back), day)).ToLookup(x => x.BatteryId);

        var rows = new List<ReportRow>();
        foreach (var battery in Batteries(context))
        {
            var today = days[battery.Id].FirstOrDefault(x => x.Date == day);
            var before = days[battery.Id].Where(x => x.Date < day).ToList();
            if (today == null && before.Count == 0)
            {
                continue;
            }

            // The average is over the days that have production, not over days nobody gauged.
            decimal? Average(Func<BatteryDailyProduction, decimal> of) => before.Count == 0 ? null : Math.Round(before.Sum(of) / before.Count, 2);
            static decimal? Less(decimal? value, decimal? average) => value == null || average == null ? null : Math.Round(value.Value - average.Value, 2);
            var (oil, water, gas) = (Average(x => x.Oil), Average(x => x.Water), Average(x => x.Gas));
            var oilDifference = Less(today?.Oil, oil);
            rows.Add(new ReportRow(
                new object?[]
                {
                    battery.Name, today?.Oil, oil, oilDifference, oilDifference == null || oil is null or 0 ? null : Math.Round(oilDifference.Value / oil.Value * 100, 1),
                    today?.Water, water, Less(today?.Water, water), today?.Gas, gas, Less(today?.Gas, gas)
                },
                BatteryId: battery.Id));
        }

        return rows;
    }
}

/// <summary>Every gauge taken, with what the tank held.</summary>
public class TankGaugesReport : BatteryReport
{
    public override string Key => "tank-gauges";
    public override string Title => "Tank gauges";
    public override string Description => "Gauges per tank per day, with barrels.";
    public override ReportDates Dates => ReportDates.Range;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("tank", "Tank"), new("product", "Product"), new("feet", "Feet", ColumnType.Integer),
        new("inches", "Inches", ColumnType.Number, 2), new("barrels", "Barrels", ColumnType.Number, 2), new("waterInOil", "Water in oil (bbl)", ColumnType.Number, 2),
        new("comments", "Comments")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.BatteryIds.ToList();
        var (from, to) = (context.From, context.To);
        var tanks = await TanksAsync(context);
        var gauges = await context.World.ListAsync<TankGauge>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to);
        var held = (await context.World.ListAsync<TankDailyVolume>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to)).ToDictionary(x => (x.TankId, x.Date));

        return ByBattery(context, gauges.Where(x => tanks.ContainsKey(x.TankId)).OrderBy(x => x.Date).ThenBy(x => tanks[x.TankId].SortOrder).ThenBy(x => tanks[x.TankId].Name),
            x => x.BatteryId,
            x =>
            {
                // Heights are kept in inches and read off the tape in feet and inches.
                var feet = Math.Floor(x.Height / 12);
                return new object?[]
                {
                    x.Date, tanks[x.TankId].Name, Product(tanks[x.TankId].Product), (int)feet, x.Height - feet * 12, held.GetValueOrDefault((x.TankId, x.Date))?.Volume,
                    x.WaterInOil, x.Comments
                };
            });
    }
}

/// <summary>What each tank in use held at the end of a day.</summary>
public class StockOnHandReport : BatteryReport
{
    public override string Key => "stock-on-hand";
    public override string Title => "Stock on hand";
    public override string Description => "Barrels in each tank on a day.";
    public override ReportDates Dates => ReportDates.Day;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("tank", "Tank"), new("product", "Product"), new("capacity", "Capacity (bbl)", ColumnType.Number, 0), new("barrels", "Barrels", ColumnType.Number, 2, Total: true),
        new("percent", "% full", ColumnType.Number, 1), new("asOf", "Known as of", ColumnType.Date)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.BatteryIds.ToList();
        var day = context.To;
        var tanks = await TanksAsync(context);
        // The latest known volume of each tank on or before the day: a tank not gauged since holds what it last held.
        var latest = (await context.World.ListAsync<TankDailyVolume>(x => ids.Contains(x.BatteryId) && x.Date <= day))
            .GroupBy(x => x.TankId).Select(x => x.OrderByDescending(v => v.Date).First()).Where(x => tanks.TryGetValue(x.TankId, out var tank) && tank.IsActive);

        return ByBattery(context, latest.OrderBy(x => tanks[x.TankId].SortOrder).ThenBy(x => tanks[x.TankId].Name), x => x.BatteryId,
            x =>
            {
                var tank = tanks[x.TankId];
                return new object?[]
                {
                    tank.Name, Product(tank.Product), tank.NominalCapacity, x.Volume,
                    tank.NominalCapacity is null or 0 ? null : Math.Round(x.Volume / tank.NominalCapacity.Value * 100, 1), x.Date
                };
            },
            x => x.IsEstimated ? "est." : null);
    }
}

/// <summary>Run tickets: what left a tank, where it went and what it tested.</summary>
public class RunTicketsReport : BatteryReport
{
    public override string Key => "run-tickets";
    public override string Title => "Run tickets";
    public override string Description => "Tickets with disposition, purchaser and barrels.";
    public override ReportDates Dates => ReportDates.Range;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("ticket", "Ticket"), new("tank", "Tank"), new("disposition", "Disposition"), new("purchaser", "Purchaser or transporter"),
        new("barrels", "Barrels", ColumnType.Number, 2, Total: true), new("gravity", "Gravity", ColumnType.Number, 1), new("bsw", "BS&W %", ColumnType.Number, 2),
        new("temperature", "Temperature", ColumnType.Number, 0), new("comments", "Comments")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.BatteryIds.ToList();
        var (from, to) = (context.From, context.To);
        var tanks = await TanksAsync(context);
        var tickets = await context.World.ListAsync<RunTicket>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to);
        return ByBattery(context, tickets.OrderBy(x => x.Date).ThenBy(x => x.TicketNumber, StringComparer.OrdinalIgnoreCase), x => x.BatteryId, x => new object?[]
        {
            x.Date, x.TicketNumber, tanks.GetValueOrDefault(x.TankId)?.Name, context.World.Name(x.DispositionId), context.World.Name(x.PurchaserTransporterId), x.Barrels,
            x.Gravity, x.BsAndW, x.Temperature, x.Comments
        });
    }
}

/// <summary>What passed through each meter, day by day, with the reading it came from.</summary>
public class MeterVolumesDailyReport : BatteryReport
{
    public override string Key => "meter-volumes-daily";
    public override string Title => "Meter volumes, daily";
    public override string Description => "Readings and volumes per meter per day.";
    public override ReportDates Dates => ReportDates.Range;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("meter", "Meter"), new("product", "Product"), new("reading", "Reading", ColumnType.Number, 2),
        new("adjustment", "Adjustment", ColumnType.Number, 2), new("volume", "Volume", ColumnType.Number, 2, Total: true)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.BatteryIds.ToList();
        var (from, to) = (context.From, context.To);
        var meters = await MetersAsync(context);
        var readings = (await context.World.ListAsync<MeterReading>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to)).ToDictionary(x => (x.MeterId, x.Date));
        var volumes = (await context.World.ListAsync<MeterDailyVolume>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to)).ToDictionary(x => (x.MeterId, x.Date));

        // A day is listed when the meter was read or has a volume: a first reading has no volume, an estimated day no reading.
        var days = readings.Keys.Union(volumes.Keys).Where(x => meters.ContainsKey(x.MeterId))
            .OrderBy(x => x.Date).ThenBy(x => meters[x.MeterId].SortOrder).ThenBy(x => meters[x.MeterId].Name).ToList();
        return ByBattery(context, days, x => meters[x.MeterId].BatteryId,
            x => new object?[]
            {
                x.Date, meters[x.MeterId].Name, Product(meters[x.MeterId].Product), readings.GetValueOrDefault(x)?.Reading, readings.GetValueOrDefault(x)?.Adjustment,
                volumes.GetValueOrDefault(x)?.Volume
            },
            x => volumes.GetValueOrDefault(x)?.IsEstimated == true ? "est." : null);
    }
}

/// <summary>Each meter month by month: where it started and ended, and what passed through.</summary>
public class MeterVolumesMonthlyReport : BatteryReport
{
    public override string Key => "meter-volumes-monthly";
    public override string Title => "Meter volumes, monthly";
    public override string Description => "First and last reading, total and average per month.";
    public override ReportDates Dates => ReportDates.MonthRange;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("month", "Month", ColumnType.Month), new("meter", "Meter"), new("product", "Product"), new("first", "First reading", ColumnType.Number, 2),
        new("last", "Last reading", ColumnType.Number, 2), new("total", "Total", ColumnType.Number, 2, Total: true), new("days", "Days", ColumnType.Integer),
        new("average", "Average per day", ColumnType.Number, 2)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.BatteryIds.ToList();
        var (from, to) = (context.From, context.To);
        var meters = await MetersAsync(context);
        var readings = (await context.World.ListAsync<MeterReading>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to))
            .ToLookup(x => (x.MeterId, Month: ReportDatesRule.MonthStart(x.Date)));
        var volumes = (await context.World.ListAsync<MeterDailyVolume>(x => ids.Contains(x.BatteryId) && x.Date >= from && x.Date <= to))
            .ToLookup(x => (x.MeterId, Month: ReportDatesRule.MonthStart(x.Date)));

        var months = readings.Select(x => x.Key).Union(volumes.Select(x => x.Key)).Where(x => meters.ContainsKey(x.MeterId))
            .OrderBy(x => x.Month).ThenBy(x => meters[x.MeterId].SortOrder).ThenBy(x => meters[x.MeterId].Name).ToList();
        return ByBattery(context, months, x => meters[x.MeterId].BatteryId, x =>
        {
            var read = readings[x].OrderBy(r => r.Date).ToList();
            var passed = volumes[x].ToList();
            var total = passed.Sum(v => v.Volume);
            return new object?[]
            {
                x.Month, meters[x.MeterId].Name, Product(meters[x.MeterId].Product), read.FirstOrDefault()?.Reading, read.LastOrDefault()?.Reading, total, passed.Count,
                passed.Count == 0 ? null : Math.Round(total / passed.Count, 2)
            };
        });
    }
}

/// <summary>
/// Days on which a tank or meter that is in use has no entry. A tank or meter is in use from its first
/// entry; one never gauged or read is not chased. Days still to come are not missing.
/// </summary>
public class MissingGaugesReport : BatteryReport
{
    public override string Key => "missing-gauges";
    public override string Title => "Missing gauges";
    public override string Description => "Days a tank or meter in use has no entry.";
    public override ReportDates Dates => ReportDates.Range;

    public override IReadOnlyList<ReportColumn> Columns { get; } =
        new ReportColumn[] { new("date", "Date", ColumnType.Date), new("item", "Tank or meter"), new("missing", "Missing") };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.BatteryIds.ToList();
        var last = context.To > context.Today ? context.Today : context.To;
        var tanks = (await TanksAsync(context)).Values.Where(x => x.IsActive).ToList();
        var meters = (await MetersAsync(context)).Values.Where(x => x.IsActive).ToList();
        // Every entry up to the last day: the first of them says when the tank or meter came into use.
        var gauged = (await context.World.ListAsync<TankGauge>(x => ids.Contains(x.BatteryId) && x.Date <= last)).ToLookup(x => x.TankId, x => x.Date);
        var read = (await context.World.ListAsync<MeterReading>(x => ids.Contains(x.BatteryId) && x.Date <= last)).ToLookup(x => x.MeterId, x => x.Date);

        var missing = new List<(Guid BatteryId, DateOnly Date, int Order, string Name, string What)>();
        void Find(Guid batteryId, int order, string name, string what, IEnumerable<DateOnly> entries)
        {
            var have = entries.ToHashSet();
            if (have.Count == 0)
            {
                return;
            }

            var first = have.Min();
            for (var day = first > context.From ? first : context.From; day <= last; day = day.AddDays(1))
            {
                if (!have.Contains(day))
                {
                    missing.Add((batteryId, day, order, name, what));
                }
            }
        }

        foreach (var tank in tanks)
        {
            Find(tank.BatteryId, 0, tank.Name, "No gauge", gauged[tank.Id]);
        }

        foreach (var meter in meters)
        {
            Find(meter.BatteryId, 1, meter.Name, "No reading", read[meter.Id]);
        }

        return ByBattery(context, missing.OrderBy(x => x.Date).ThenBy(x => x.Order).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase), x => x.BatteryId,
            x => new object?[] { x.Date, x.Name, x.What });
    }
}

/// <summary>Each battery with its tanks, its meters and the wells that flow to it today.</summary>
public class BatterySetupReport : BatteryReport
{
    public override string Key => "battery-setup";
    public override string Title => "Battery setup";
    public override string Description => "Each battery with its tanks, meters and wells.";
    public override ReportDates Dates => ReportDates.None;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("kind", "Kind"), new("name", "Name"), new("product", "Product"), new("capacity", "Capacity (bbl)", ColumnType.Number, 0), new("notes", "Notes")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var tanks = (await TanksAsync(context)).Values.ToLookup(x => x.BatteryId);
        var meters = (await MetersAsync(context)).Values.ToLookup(x => x.BatteryId);
        var flowing = context.World.Completions.Values.Select(x => (Completion: x, Now: x.On(context.Today))).Where(x => x.Now?.BatteryId != null)
            .ToLookup(x => x.Now!.BatteryId!.Value);

        var rows = new List<ReportRow>();
        foreach (var battery in Batteries(context))
        {
            void Row(params object?[] cells) => rows.Add(new ReportRow(cells, BatteryId: battery.Id, Group: battery.Name));

            var about = new[]
            {
                context.World.Name(battery.RouteId), battery.IsActive ? null : "Out of use",
                battery.ClosedThrough == null ? null : $"closed through {battery.ClosedThrough.Value.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}"
            };
            Row("Battery", battery.Name, null, null, string.Join(" · ", about.Where(x => !x.IsNullOrWhiteSpace())).NullIfEmpty());

            foreach (var tank in tanks[battery.Id].OrderBy(x => x.SortOrder).ThenBy(x => x.Name))
            {
                var how = tank.UsesStrapTable ? "Strap table" : $"{tank.BarrelsPerInch.ToString("0.####", CultureInfo.InvariantCulture)} bbl per inch";
                Row("Tank", tank.Name, Product(tank.Product), tank.NominalCapacity, tank.IsActive ? how : $"Out of use · {how}");
            }

            foreach (var meter in meters[battery.Id].OrderBy(x => x.SortOrder).ThenBy(x => x.Name))
            {
                var counts = meter.Counts switch { MeterCounts.Counted => "Counted", MeterCounts.Deducted => "Deducted", _ => "Not counted" };
                Row("Meter", meter.Name, Product(meter.Product), null, meter.IsActive ? counts : $"Out of use · {counts}");
            }

            // The wells the user can see that flow here today.
            foreach (var well in flowing[battery.Id].OrderBy(x => x.Completion.Well.Lease.Name).ThenBy(x => x.Completion.Well.Well.WellNumber, WellNumberOrder.Instance)
                         .ThenBy(x => x.Completion.Completion.Number))
            {
                Row("Well", well.Completion.Name, context.World.Name(well.Now!.ClassId), null, context.World.Name(well.Now.StatusId));
            }
        }

        return rows;
    }
}
