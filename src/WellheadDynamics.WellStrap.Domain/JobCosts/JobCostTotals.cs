using System;
using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.JobCosts;

/// <summary>The arithmetic of job costs, in one place so that a screen and a report cannot disagree.</summary>
public static class JobCostTotals
{
    /// <summary>Amounts are whole cents, so a total is their plain sum: nothing is rounded.</summary>
    public static decimal Sum(IEnumerable<decimal> amounts) => amounts.Sum();

    /// <summary>What is left of the budget, and the share of it spent as a percentage to one decimal.</summary>
    public static (decimal? Remaining, decimal? PercentSpent) Against(decimal spent, decimal? afeAmount) =>
        afeAmount is null or <= 0
            ? (null, null)
            : (afeAmount - spent, Math.Round(spent / afeAmount.Value * 100, 1, MidpointRounding.AwayFromZero));

    /// <summary>How an AFE number is matched between events: without regard to case or the space around it.</summary>
    public static string? AfeKey(string? number) => string.IsNullOrWhiteSpace(number) ? null : number.Trim().ToUpperInvariant();

    /// <summary>
    /// The budget of an AFE that several events carry. Each may have been given the amount, and they
    /// ought to agree; where they do not, the largest is taken, so that none is counted twice.
    /// </summary>
    public static decimal? SharedBudget(IEnumerable<decimal?> afeAmounts) => afeAmounts.Max();
}
