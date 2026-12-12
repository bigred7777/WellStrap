using System;
using System.Collections.Generic;
using System.Linq;
using WellheadDynamics.WellStrap.Gauging;

namespace WellheadDynamics.WellStrap.Production;

/// <summary>
/// One completion taking part in a battery's allocation of one product on one day.
/// </summary>
/// <param name="Name">How the well is known; settles ties.</param>
/// <param name="IsProducing">Its status on the day is a producing one.</param>
/// <param name="WasJustShutIn">It is not producing, its status changed that day, and it was producing the day before.</param>
/// <param name="BasisRate">The daily rate of the test it shares by; null when it has none.</param>
/// <param name="BasisIsFullDayTestToday">That test is dated this day and ran exactly 24 hours.</param>
/// <param name="HoursDown">How much of the day its well was down, from the well's events: 0 to the day's length.</param>
/// <param name="DayHours">The day's length: 24, or 23 or 25 on a day the tenant's clocks change.</param>
public record Participant(
    Guid CompletionId, string Name, bool IsProducing, bool WasJustShutIn, decimal? BasisRate, bool BasisIsFullDayTestToday, decimal HoursDown = 0,
    decimal DayHours = 24)
{
    /// <summary>
    /// The share of the day the well was up. A well tested for the whole of the day was up for the whole
    /// of it, whatever its events say: the test is the better evidence.
    /// </summary>
    public decimal UpShare => BasisIsFullDayTestToday ? 1 : (DayHours - Math.Clamp(HoursDown, 0, DayHours)) / DayHours;
}

/// <summary>What one product's allocation came to for a battery and day.</summary>
/// <param name="Wells">Each participant's volume and share; empty unless allocated.</param>
/// <param name="EffectiveTotal">The sum of the rates the wells shared by; zero unless they shared by rates.</param>
/// <param name="LackingTest">How many wells had no test, when that is why the day was not allocated.</param>
public record ProductResult(
    AllocationStatus Status, IReadOnlyDictionary<Guid, (decimal Volume, decimal Share)> Wells, decimal EffectiveTotal, int LackingTest);

/// <summary>
/// The allocation rule, free of any storage: how one product a battery made on one day is shared among
/// the completions flowing to it. Oil, water and gas each go through it on their own.
/// </summary>
public static class AllocationRules
{
    private static readonly IReadOnlyDictionary<Guid, (decimal, decimal)> Nobody = new Dictionary<Guid, (decimal, decimal)>();

    /// <summary>
    /// A producing well shares by its test rate for the part of the day it was up; one down all day takes
    /// no part. When that would leave nobody who was up, the day is shared as if nobody had been down:
    /// what the battery made, some well made.
    /// </summary>
    public static ProductResult Share(decimal? batteryFigure, IReadOnlyList<Participant> participants)
    {
        var result = ShareBy(batteryFigure, participants);
        var someoneWasDown = participants.Any(x => x.IsProducing && x.UpShare < 1);
        var nobodyWasUp = !participants.Any(x => x.IsProducing && x.UpShare > 0);
        return someoneWasDown && nobodyWasUp && batteryFigure is not (null or 0)
            ? ShareBy(batteryFigure, participants.Select(x => x with { HoursDown = 0 }).ToList())
            : result;
    }

    private static ProductResult ShareBy(decimal? batteryFigure, IReadOnlyList<Participant> participants)
    {
        if (batteryFigure == null)
        {
            return new ProductResult(AllocationStatus.NotGauged, Nobody, 0, 0);
        }

        var figure = batteryFigure.Value;
        if (figure == 0)
        {
            // Nothing was made, so nobody made any of it; no test is needed to say so.
            return Allocated(figure, participants, participants.ToDictionary(x => x.CompletionId, _ => 0m), 0);
        }

        // A well counts as producing when its status says so, or when it was tested for the whole of this day.
        // A producing well down for the whole day is, for the day, not producing.
        bool Up(Participant x) => x.IsProducing && x.UpShare > 0;
        decimal? Effective(Participant x) => Up(x) ? x.BasisRate * x.UpShare : x.BasisIsFullDayTestToday ? x.BasisRate : 0;
        var counting = participants.Where(x => Up(x) || (x.BasisIsFullDayTestToday && x.BasisRate > 0)).ToList();

        if (counting.Count == 1 && Up(counting[0]))
        {
            return Allocated(figure, participants, participants.ToDictionary(x => x.CompletionId, x => x == counting[0] ? 1m : 0m), 0);
        }

        if (counting.Count == 0)
        {
            // What a battery made on the day its wells went down belongs to those wells.
            var shutIn = participants.Where(x => x.WasJustShutIn).ToList();
            if (shutIn.Count == 0)
            {
                return new ProductResult(AllocationStatus.NoProducingWell, Nobody, 0, 0);
            }

            var untested = shutIn.Count(x => x.BasisRate == null);
            return untested > 0
                ? new ProductResult(AllocationStatus.NoTest, Nobody, 0, untested)
                : ByRate(figure, participants, x => x.WasJustShutIn ? x.BasisRate!.Value : 0, shutIn);
        }

        var lacking = counting.Count(x => x.BasisRate == null);
        return lacking > 0
            ? new ProductResult(AllocationStatus.NoTest, Nobody, 0, lacking)
            : ByRate(figure, participants, x => Effective(x) ?? 0, counting);
    }

    /// <summary>Shares by rate among <paramref name="sharing"/>, or evenly among them when their rates are all zero.</summary>
    private static ProductResult ByRate(
        decimal figure, IReadOnlyList<Participant> participants, Func<Participant, decimal> rate, IReadOnlyList<Participant> sharing)
    {
        var total = participants.Sum(rate);
        var shares = participants.ToDictionary(
            x => x.CompletionId,
            x => total == 0 ? (sharing.Contains(x) ? 1m / sharing.Count : 0m) : rate(x) / total);
        return Allocated(figure, participants, shares, total);
    }

    /// <summary>
    /// Volumes to the hundredth. Whatever rounding leaves over goes to the well with the largest share,
    /// the first by name on a tie, so the wells add up to the battery.
    /// </summary>
    private static ProductResult Allocated(
        decimal figure, IReadOnlyList<Participant> participants, Dictionary<Guid, decimal> shares, decimal effectiveTotal)
    {
        var volumes = shares.ToDictionary(x => x.Key, x => GaugingMath.Round(figure * x.Value));
        var holder = participants
            .OrderByDescending(x => shares[x.CompletionId]).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.CompletionId)
            .FirstOrDefault();
        if (holder != null && shares[holder.CompletionId] > 0)
        {
            volumes[holder.CompletionId] += figure - volumes.Values.Sum();
        }

        return new ProductResult(
            AllocationStatus.Allocated,
            shares.ToDictionary(x => x.Key, x => (volumes[x.Key], Math.Round(x.Value, 10))),
            effectiveTotal, 0);
    }
}
