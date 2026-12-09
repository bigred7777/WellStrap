using System;
using System.Collections.Generic;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>
/// A tank's measured barrels at a list of heights, in force from a date.
/// A tank that is strapped again gets a new table, so earlier days keep the table they were gauged under.
/// </summary>
public class StrapTable : AuditedAggregateRoot<Guid>, IMultiTenant
{
    private readonly List<StrapTableRow> _rows = new();

    public Guid? TenantId { get; private set; }

    public Guid TankId { get; private set; }

    public DateOnly EffectiveDate { get; private set; }

    public IReadOnlyCollection<StrapTableRow> Rows => _rows;

    protected StrapTable()
    {
    }

    public StrapTable(Guid id, Guid tankId, DateOnly effectiveDate, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        TankId = tankId;
        EffectiveDate = effectiveDate;
    }

    /// <summary>Replaces the rows. Heights must go up from row to row.</summary>
    public void SetRows(IEnumerable<StrapRow> rows, Func<Guid> newId)
    {
        // Kept as the database keeps them: barrels to the hundredth, barrels per inch to four places.
        var list = rows
            .Select(x => new StrapRow(x.Height, GaugingMath.Round(x.Barrels), Math.Round(x.BarrelsPerInch, 4, MidpointRounding.AwayFromZero)))
            .ToList();
        if (list.Count == 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Gauging.StrapTableEmpty);
        }

        for (var i = 0; i < list.Count; i++)
        {
            var row = list[i];
            if (!TankTable.IsValidHeight(row.Height))
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.InvalidHeight);
            }

            if (row.BarrelsPerInch <= 0 || row.BarrelsPerInch > GaugingConsts.MaxBarrelsPerInch)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.InvalidFactor);
            }

            if (row.Barrels < 0)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.NegativeValue).WithData("Field", "Barrels");
            }

            if (row.Barrels > GaugingConsts.MaxVolume)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.OutOfRange).WithData("Field", "Barrels");
            }

            if (i > 0 && row.Height <= list[i - 1].Height)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Gauging.StrapRowsOutOfOrder);
            }
        }

        _rows.Clear();
        _rows.AddRange(list.Select(x => new StrapTableRow(newId(), Id, x, TenantId)));
    }

    /// <summary>
    /// The rows that give the tank's barrels on a date: those of the latest table in force on or before it,
    /// or none when the tank does not use strap tables or none has started yet.
    /// </summary>
    public static IReadOnlyList<StrapRow>? RowsInForce(Tank tank, IEnumerable<StrapTable> tablesOfTheTank, DateOnly date)
    {
        if (!tank.UsesStrapTable)
        {
            return null;
        }

        return tablesOfTheTank
            .Where(x => x.TankId == tank.Id && x.EffectiveDate <= date)
            .OrderByDescending(x => x.EffectiveDate)
            .FirstOrDefault()?.ToRows();
    }

    /// <summary>The rows in height order, as the volume arithmetic takes them.</summary>
    public IReadOnlyList<StrapRow> ToRows() =>
        _rows.OrderBy(x => x.Height).Select(x => new StrapRow(x.Height, x.Barrels, x.BarrelsPerInch)).ToList();
}

public class StrapTableRow : Entity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public Guid StrapTableId { get; private set; }

    /// <summary>Inches.</summary>
    public decimal Height { get; private set; }

    /// <summary>Barrels in the tank at this height.</summary>
    public decimal Barrels { get; private set; }

    /// <summary>Barrels for each inch just below this height.</summary>
    public decimal BarrelsPerInch { get; private set; }

    protected StrapTableRow()
    {
    }

    internal StrapTableRow(Guid id, Guid strapTableId, StrapRow row, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        StrapTableId = strapTableId;
        Height = row.Height;
        Barrels = row.Barrels;
        BarrelsPerInch = row.BarrelsPerInch;
    }
}
