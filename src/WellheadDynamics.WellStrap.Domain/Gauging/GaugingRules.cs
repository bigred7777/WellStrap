using System;
using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>
/// How entries become daily volumes. Everything here works on records already in memory, so the
/// same rules serve a single save, a full rebuild, and the check that the two agree.
/// </summary>
public static class GaugingRules
{
    /// <summary>The barrels a tank holds at a gauge, by the strap table in force that day or else by its factor.</summary>
    public static decimal TankBarrels(Tank tank, IEnumerable<StrapTable> tables, DateOnly date, decimal height) =>
        GaugingMath.Round(TankTable.Barrels(height, tank.BarrelsPerInch, StrapTable.RowsInForce(tank, tables, date)));

    /// <summary>The gross barrels of a run ticket: as written on it, or the opening gauge less the closing gauge.</summary>
    public static decimal TicketBarrels(RunTicket ticket, Tank tank, IEnumerable<StrapTable> tables)
    {
        if (ticket.Barrels != null)
        {
            return ticket.Barrels.Value;
        }

        return TankBarrels(tank, tables, ticket.Date, ticket.OpeningHeight ?? 0)
               - TankBarrels(tank, tables, ticket.Date, ticket.ClosingHeight ?? 0);
    }

    /// <summary>
    /// A tank's days from its gauges, oldest first. A gauged day holds what was measured; days missed
    /// between two gauges lie on the straight line between them and are estimates. Days after the last
    /// gauge have nothing. When the first gauge given is only there to start from, its own day is left out.
    /// </summary>
    public static IEnumerable<TankDay> TankDays(
        Tank tank, IReadOnlyList<TankGauge> gauges, IReadOnlyCollection<StrapTable> tables, bool includeFirst = true)
    {
        for (var i = 0; i < gauges.Count; i++)
        {
            var gauge = gauges[i];
            var volume = TankBarrels(tank, tables, gauge.Date, gauge.Height);
            if (i == 0)
            {
                if (includeFirst)
                {
                    yield return new TankDay(tank.Id, gauge.Date, volume, gauge.WaterInOil, false, 1);
                }

                continue;
            }

            var before = gauges[i - 1];
            var volumeBefore = TankBarrels(tank, tables, before.Date, before.Height);
            var volumes = GaugingMath.Interpolate(new DatedValue(before.Date, volumeBefore), new DatedValue(gauge.Date, volume));
            var waters = GaugingMath.Interpolate(
                new DatedValue(before.Date, before.WaterInOil), new DatedValue(gauge.Date, gauge.WaterInOil));
            foreach (var (v, w) in volumes.Zip(waters))
            {
                yield return new TankDay(tank.Id, v.Date, v.Value, w.Value, v.IsEstimated, v.DaysCovered);
            }
        }
    }

    /// <summary>
    /// A meter's days from its readings, oldest first. A day's volume is the reading less the reading
    /// before it, plus the adjustment; over a gap it is shared equally and every share is an estimate.
    /// The first reading there ever was gives its adjustment only.
    /// </summary>
    public static IEnumerable<MeterDay> MeterDays(Guid meterId, IReadOnlyList<MeterReading> readings, bool includeFirst = true) =>
        MeterDays(meterId, readings.Select(x => (x.Date, x.Reading, x.Adjustment)).ToList(), includeFirst);

    /// <summary>The same rule for any meter that holds a running total, an injection meter included.</summary>
    public static IEnumerable<MeterDay> MeterDays(
        Guid meterId, IReadOnlyList<(DateOnly Date, decimal Reading, decimal Adjustment)> readings, bool includeFirst = true)
    {
        for (var i = 0; i < readings.Count; i++)
        {
            var reading = readings[i];
            if (i == 0)
            {
                if (includeFirst)
                {
                    yield return new MeterDay(meterId, reading.Date, reading.Adjustment, false, 1);
                }

                continue;
            }

            var before = readings[i - 1];
            var volume = reading.Reading - before.Reading + reading.Adjustment;
            foreach (var day in GaugingMath.Spread(before.Date, reading.Date, volume))
            {
                yield return new MeterDay(meterId, day.Date, day.Value, day.IsEstimated, day.DaysCovered);
            }
        }
    }

    /// <summary>Everything about a battery that one of its days is worked out from.</summary>
    public class BatteryInputs
    {
        public required IReadOnlyDictionary<Guid, Tank> Tanks { get; init; }
        public required IReadOnlyDictionary<Guid, Meter> Meters { get; init; }
        public required IReadOnlyCollection<StrapTable> StrapTables { get; init; }
        public required ILookup<DateOnly, TankDay> TankDays { get; init; }
        public required ILookup<DateOnly, MeterDay> MeterDays { get; init; }
        public required ILookup<DateOnly, RunTicket> Tickets { get; init; }
        public required IReadOnlyDictionary<DateOnly, DirectEntry> Directs { get; init; }

        /// <summary>Every date on which the battery has something entered or estimated.</summary>
        public IEnumerable<DateOnly> Dates() => TankDays.Select(x => x.Key)
            .Concat(MeterDays.Select(x => x.Key))
            .Concat(Tickets.Select(x => x.Key))
            .Concat(Directs.Keys)
            .Distinct();
    }

    /// <summary>
    /// A battery's production for one day, or nothing when the day has no entry and no estimate.
    ///
    /// Oil is what counted oil meters passed, less deducted ones, plus what oil stock grew by since
    /// the day before, plus what was hauled from oil tanks, plus oil typed in directly. Water is the
    /// same, with the water lying in oil tanks moved from oil stock to water stock. Gas is meters and
    /// direct entry only. A tank with no volume on either day adds nothing to the stock change, so a
    /// tank's first gauge is opening stock, not production.
    /// </summary>
    public static BatteryDay? BatteryDay(DateOnly date, BatteryInputs inputs)
    {
        var today = inputs.TankDays[date].ToList();
        var meterDays = inputs.MeterDays[date].ToList();
        var tickets = inputs.Tickets[date].ToList();
        inputs.Directs.TryGetValue(date, out var direct);
        if (today.Count == 0 && meterDays.Count == 0 && tickets.Count == 0 && direct == null)
        {
            return null;
        }

        var yesterday = inputs.TankDays[date.AddDays(-1)].ToDictionary(x => x.TankId);
        decimal oilStock = 0, oilPrevious = 0, waterStock = 0, waterPrevious = 0;
        bool oilEstimated = false, waterEstimated = false, gasEstimated = false;
        foreach (var now in today)
        {
            if (!inputs.Tanks.TryGetValue(now.TankId, out var tank) || !yesterday.TryGetValue(now.TankId, out var before))
            {
                continue;
            }

            var estimated = now.IsEstimated || before.IsEstimated;
            if (tank.Product == TankProduct.Oil)
            {
                oilStock += now.Volume - now.WaterInOil;
                oilPrevious += before.Volume - before.WaterInOil;
                waterStock += now.WaterInOil;
                waterPrevious += before.WaterInOil;
                oilEstimated |= estimated;
                waterEstimated |= estimated && (now.WaterInOil != 0 || before.WaterInOil != 0);
            }
            else if (tank.Product == TankProduct.Water)
            {
                waterStock += now.Volume;
                waterPrevious += before.Volume;
                waterEstimated |= estimated;
            }
        }

        decimal oilMeters = 0, waterMeters = 0, gasMeters = 0;
        foreach (var day in meterDays)
        {
            if (!inputs.Meters.TryGetValue(day.MeterId, out var meter) || meter.Counts == MeterCounts.NotCounted)
            {
                continue;
            }

            var volume = meter.Counts == MeterCounts.Deducted ? -day.Volume : day.Volume;
            switch (meter.Product)
            {
                case MeterProduct.Oil:
                    oilMeters += volume;
                    oilEstimated |= day.IsEstimated;
                    break;
                case MeterProduct.Water:
                    waterMeters += volume;
                    waterEstimated |= day.IsEstimated;
                    break;
                case MeterProduct.Gas:
                    gasMeters += volume;
                    gasEstimated |= day.IsEstimated;
                    break;
            }
        }

        decimal oilTickets = 0, waterTickets = 0;
        foreach (var ticket in tickets)
        {
            if (!inputs.Tanks.TryGetValue(ticket.TankId, out var tank))
            {
                continue;
            }

            var barrels = TicketBarrels(ticket, tank, inputs.StrapTables);
            if (tank.Product == TankProduct.Oil)
            {
                oilTickets += barrels;
            }
            else if (tank.Product == TankProduct.Water)
            {
                waterTickets += barrels;
            }
        }

        return new BatteryDay(
            date,
            new ProductParts(oilStock, oilPrevious, oilMeters, oilTickets, direct?.Oil ?? 0),
            new ProductParts(waterStock, waterPrevious, waterMeters, waterTickets, direct?.Water ?? 0),
            gasMeters, direct?.Gas ?? 0, oilEstimated, waterEstimated, gasEstimated);
    }
}
