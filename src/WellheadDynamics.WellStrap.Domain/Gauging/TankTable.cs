using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>One line of a strap table: at this height the tank holds this much, and near it an inch is worth this much.</summary>
public record StrapRow(decimal Height, decimal Barrels, decimal BarrelsPerInch);

/// <summary>Turns a gauge height into barrels.</summary>
public static class TankTable
{
    public const decimal MaxHeight = 600m;

    /// <summary>A gauge is read to the quarter inch, from empty to 50 feet.</summary>
    public static bool IsValidHeight(decimal height)
    {
        return height >= 0 && height <= MaxHeight && height * 4 == decimal.Truncate(height * 4);
    }

    /// <summary>
    /// The barrels in a tank at a height, in inches. Without a strap table it is the height times the
    /// tank's factor. With one, the nearest row at or above the gauge is taken and backed off by that
    /// row's barrels per inch; above the top row the top row is added to. Not rounded.
    /// </summary>
    public static decimal Barrels(decimal height, decimal barrelsPerInch, IReadOnlyList<StrapRow>? rowsInForce)
    {
        if (rowsInForce == null || rowsInForce.Count == 0)
        {
            return height * barrelsPerInch;
        }

        var above = rowsInForce.Where(x => x.Height >= height).OrderBy(x => x.Height).FirstOrDefault();
        if (above != null)
        {
            return above.Barrels - (above.Height - height) * above.BarrelsPerInch;
        }

        var top = rowsInForce.OrderByDescending(x => x.Height).First();
        return top.Barrels + (height - top.Height) * top.BarrelsPerInch;
    }
}
