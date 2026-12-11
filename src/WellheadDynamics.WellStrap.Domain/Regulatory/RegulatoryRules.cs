using System;
using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.Regulatory;

/// <summary>What a disposition was entered as.</summary>
public enum DispositionSource
{
    Meter = 1,
    Ticket = 2,
    DirectEntry = 3
}

/// <summary>Where some of a battery day's oil or gas went. A null code is a volume nobody has given a code.</summary>
public record DayDisposition(bool IsOil, Guid? CodeId, DispositionSource Source, decimal Volume);

/// <summary>One battery day: its oil stock before and after, and where that day's oil and gas went.</summary>
public record RegulatoryBatteryDay(DateOnly Date, decimal OilStock, decimal OilPreviousStock, IReadOnlyList<DayDisposition> Dispositions);

/// <summary>
/// One completion's allocation on a battery day, with the regulatory ID its production is reported
/// under (null when it has none). <paramref name="Hidden"/> marks a completion the caller may not
/// see: it is worked out apart so that what is left is right, and its line is not shown.
/// </summary>
public record RegulatoryWellDay(
    DateOnly Date, string? RegulatoryId, Guid CompletionId, decimal Oil, decimal Gas, decimal? OilShare, decimal? GasShare, bool Hidden = false);

public enum LineKind
{
    Id = 1,

    /// <summary>Production of completions that have no regulatory ID.</summary>
    NoId = 2,

    /// <summary>What the battery made or moved on days nobody was allocated, so that the battery still adds up.</summary>
    NotAllocated = 3,

    /// <summary>Completions the caller may not see.</summary>
    Hidden = 4
}

/// <summary>A line's volume under one code, by what it was entered as.</summary>
public record DispositionTotal(bool IsOil, Guid? CodeId, decimal Meters, decimal Tickets, decimal Direct)
{
    public decimal Total => Meters + Tickets + Direct;
}

/// <summary>A month of one regulatory ID on one battery. Opening plus production less every disposition is closing.</summary>
public record RegulatoryLine(
    LineKind Kind, string? RegulatoryId, IReadOnlyCollection<Guid> CompletionIds, decimal OilOpening, decimal OilProduction, decimal OilClosing,
    decimal GasProduction, IReadOnlyList<DispositionTotal> Dispositions)
{
    public decimal OilDispositions => Dispositions.Where(x => x.IsOil && x.CodeId != null).Sum(x => x.Total);
    public decimal OilNoCode => Dispositions.Where(x => x.IsOil && x.CodeId == null).Sum(x => x.Total);
    public decimal GasDispositions => Dispositions.Where(x => !x.IsOil && x.CodeId != null).Sum(x => x.Total);
    public decimal GasNoCode => Dispositions.Where(x => !x.IsOil && x.CodeId == null).Sum(x => x.Total);
}

/// <summary>
/// The monthly statement's arithmetic. A battery's dispositions for a day are shared to a line by
/// that line's share of the day's allocation of the same product; its opening stock by the line's
/// share of the month's allocated oil. A line's closing stock is its opening stock plus what it
/// made less what left, so every line balances. Whatever the lines do not take (a day nobody was
/// allocated, the last hundredth of a rounded share) is the "not allocated" line, so the lines of
/// a battery always add up to the battery's own production and stock.
/// </summary>
public static class RegulatoryRules
{
    /// <summary>A completion's regulatory ID: its own, else its well's, else its lease's; null when all are blank.</summary>
    public static string? Key(string? completionId, string? wellId, string? leaseId) =>
        new[] { completionId, wellId, leaseId }.Select(x => x?.Trim()).FirstOrDefault(x => !string.IsNullOrEmpty(x));

    /// <summary>To a whole barrel or MCF, halves away from zero. Used only where a figure is shown.</summary>
    public static decimal Whole(decimal value) => Math.Round(value, 0, MidpointRounding.AwayFromZero);

    private record struct LineKey(LineKind Kind, string? Id);

    private class Sums
    {
        public readonly HashSet<Guid> Completions = new();
        public readonly Dictionary<(bool IsOil, Guid? CodeId), decimal[]> Dispositions = new();
        public decimal Opening, Oil, Gas;

        public void Add(DayDisposition disposition, decimal share)
        {
            if (!Dispositions.TryGetValue((disposition.IsOil, disposition.CodeId), out var bySource))
            {
                Dispositions[(disposition.IsOil, disposition.CodeId)] = bySource = new decimal[3];
            }

            bySource[(int)disposition.Source - 1] += disposition.Volume * share;
        }
    }

    public static IReadOnlyList<RegulatoryLine> Lines(decimal batteryOpening, IReadOnlyList<RegulatoryBatteryDay> days, IReadOnlyList<RegulatoryWellDay> wellDays)
    {
        static LineKey KeyOf(RegulatoryWellDay x) => x.Hidden ? new(LineKind.Hidden, null) : x.RegulatoryId == null ? new(LineKind.NoId, null) : new(LineKind.Id, x.RegulatoryId);

        var sums = new Dictionary<LineKey, Sums>();
        Sums Of(LineKey key) => sums.TryGetValue(key, out var found) ? found : sums[key] = new Sums();
        var rest = Of(new LineKey(LineKind.NotAllocated, null));

        foreach (var wellDay in wellDays)
        {
            var line = Of(KeyOf(wellDay));
            line.Completions.Add(wellDay.CompletionId);
            line.Oil += wellDay.Oil;
            line.Gas += wellDay.Gas;
        }

        // Opening stock by each line's part of the month's oil; with no oil allocated it belongs to nobody.
        var monthOil = wellDays.Sum(x => x.Oil);
        foreach (var (key, line) in sums)
        {
            line.Opening = key.Kind == LineKind.NotAllocated ? (monthOil == 0 ? batteryOpening : 0) : monthOil == 0 ? 0 : batteryOpening * line.Oil / monthOil;
        }

        var byDate = wellDays.ToLookup(x => x.Date);
        foreach (var day in days)
        {
            var shares = byDate[day.Date].GroupBy(KeyOf).Select(x => (Line: Of(x.Key), Oil: x.Sum(w => w.OilShare ?? 0), Gas: x.Sum(w => w.GasShare ?? 0))).ToList();
            var oilLeft = 1 - shares.Sum(x => x.Oil);
            var gasLeft = 1 - shares.Sum(x => x.Gas);
            foreach (var disposition in day.Dispositions)
            {
                foreach (var share in shares)
                {
                    share.Line.Add(disposition, disposition.IsOil ? share.Oil : share.Gas);
                }

                rest.Add(disposition, disposition.IsOil ? oilLeft : gasLeft);
            }
        }

        // What the battery made is what left it plus what its stock grew by. The lines took their allocations; the rest is nobody's.
        var batteryOil = days.Sum(x => x.OilStock - x.OilPreviousStock + x.Dispositions.Where(d => d.IsOil).Sum(d => d.Volume));
        var batteryGas = days.Sum(x => x.Dispositions.Where(d => !d.IsOil).Sum(d => d.Volume));
        rest.Oil = batteryOil - wellDays.Sum(x => x.Oil);
        rest.Gas = batteryGas - wellDays.Sum(x => x.Gas);

        return sums
            .Select(x =>
            {
                var dispositions = x.Value.Dispositions
                    .Select(d => new DispositionTotal(d.Key.IsOil, d.Key.CodeId, d.Value[0], d.Value[1], d.Value[2]))
                    .Where(d => d.Meters != 0 || d.Tickets != 0 || d.Direct != 0).ToList();
                var closing = x.Value.Opening + x.Value.Oil - dispositions.Where(d => d.IsOil).Sum(d => d.Total);
                return new RegulatoryLine(x.Key.Kind, x.Key.Id, x.Value.Completions.ToList(), x.Value.Opening, x.Value.Oil, closing, x.Value.Gas, dispositions);
            })
            .Where(x => !IsEmpty(x))
            .OrderBy(x => x.Kind == LineKind.Id ? 0 : x.Kind == LineKind.NoId ? 1 : x.Kind == LineKind.NotAllocated ? 2 : 3)
            .ThenBy(x => x.RegulatoryId, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// A line with nothing in it is left out. For the "not allocated" line that means nothing that would show:
    /// it also collects the last hundredth of rounded shares, which is not worth a line of zeros.
    /// </summary>
    private static bool IsEmpty(RegulatoryLine line) =>
        new[] { line.OilOpening, line.OilProduction, line.OilClosing, line.GasProduction }.Concat(line.Dispositions.Select(x => x.Total))
            .All(x => line.Kind == LineKind.NotAllocated ? Whole(x) == 0 : x == 0);
}
