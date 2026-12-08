using System;
using Shouldly;
using Volo.Abp;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Operators;
using Xunit;

namespace WellheadDynamics.WellStrap.Domain.Gauging;

public class EquipmentTests
{
    private static StrapTable Table() => new(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 1, 1));

    [Fact]
    public void A_strap_table_needs_at_least_one_row()
    {
        var ex = Should.Throw<BusinessException>(() => Table().SetRows(Array.Empty<StrapRow>(), Guid.NewGuid));
        ex.Code.ShouldBe("WellStrap:Gauging:StrapTableEmpty");
    }

    [Fact]
    public void Strap_rows_must_ascend_without_repeats()
    {
        Should.Throw<BusinessException>(() => Table().SetRows(
                new StrapRow[] { new(24, 40, 1.66m), new(12, 20, 1.65m) }, Guid.NewGuid))
            .Code.ShouldBe("WellStrap:Gauging:StrapRowsOutOfOrder");
        Should.Throw<BusinessException>(() => Table().SetRows(
                new StrapRow[] { new(12, 20, 1.65m), new(12, 20, 1.65m) }, Guid.NewGuid))
            .Code.ShouldBe("WellStrap:Gauging:StrapRowsOutOfOrder");

        var table = Table();
        table.SetRows(new StrapRow[] { new(12, 19.8m, 1.65m), new(48, 79.6m, 1.66m) }, Guid.NewGuid);
        table.ToRows().ShouldBe(new StrapRow[] { new(12, 19.8m, 1.65m), new(48, 79.6m, 1.66m) });
    }

    [Fact]
    public void A_strap_row_needs_a_quarter_inch_height_and_a_factor_above_zero()
    {
        Should.Throw<BusinessException>(() => Table().SetRows(new StrapRow[] { new(12.1m, 20, 1.65m) }, Guid.NewGuid))
            .Code.ShouldBe("WellStrap:Gauging:InvalidHeight");
        Should.Throw<BusinessException>(() => Table().SetRows(new StrapRow[] { new(12, 20, 0) }, Guid.NewGuid))
            .Code.ShouldBe("WellStrap:Gauging:InvalidFactor");
        Should.Throw<BusinessException>(() => Table().SetRows(new StrapRow[] { new(12, -1, 1.65m) }, Guid.NewGuid))
            .Code.ShouldBe("WellStrap:Gauging:NegativeValue");
    }

    [Fact]
    public void A_tank_factor_must_be_above_zero()
    {
        foreach (var factor in new[] { 0m, -1.67m })
        {
            Should.Throw<BusinessException>(() => new Tank(
                    Guid.NewGuid(), Guid.NewGuid(), new TankValues("1", TankProduct.Oil, factor)))
                .Code.ShouldBe("WellStrap:Gauging:InvalidFactor");
        }

        new Tank(Guid.NewGuid(), Guid.NewGuid(), new TankValues(" 1 ", TankProduct.Oil, 1.67m)).Name.ShouldBe("1");
    }

    [Fact]
    public void A_battery_is_closed_on_and_before_its_closed_through_date()
    {
        var battery = new Battery(Guid.NewGuid(), Guid.NewGuid(), "Central");
        battery.IsClosedOn(new DateOnly(2026, 11, 30)).ShouldBeFalse();

        battery.ClosedThrough = new DateOnly(2026, 11, 30);
        battery.IsClosedOn(new DateOnly(2026, 11, 29)).ShouldBeTrue();
        battery.IsClosedOn(new DateOnly(2026, 11, 30)).ShouldBeTrue();
        battery.IsClosedOn(new DateOnly(2026, 12, 1)).ShouldBeFalse();
    }
}
