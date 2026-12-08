using System;
using System.Linq;
using Shouldly;
using Volo.Abp;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Domain.Wells;

public class WellTests
{
    private static Well NewWell() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "1", null, null);

    [Fact]
    public void New_well_has_wellbore_number_1()
    {
        NewWell().Wellbores.Single().Number.ShouldBe(1);
    }

    [Fact]
    public void Second_wellbore_is_number_2()
    {
        var well = NewWell();
        well.AddWellbore(Guid.NewGuid()).Number.ShouldBe(2);
    }

    [Fact]
    public void Last_wellbore_cannot_be_removed()
    {
        var well = NewWell();
        Should.Throw<BusinessException>(() => well.RemoveWellbore(well.Wellbores.Single().Id))
            .Code.ShouldBe("WellStrap:Wells:LastWellbore");
    }

    [Fact]
    public void Plug_back_depth_below_total_depth_is_refused()
    {
        var bore = NewWell().Wellbores.Single();
        Should.Throw<BusinessException>(() => bore.SetDepths(8000, 8500))
            .Code.ShouldBe("WellStrap:Wells:PlugBackBelowTotalDepth");
        bore.SetDepths(8500, 8000);
        bore.PlugBackDepth.ShouldBe(8000);
    }

    [Fact]
    public void Latitude_without_longitude_is_refused()
    {
        var bore = NewWell().Wellbores.Single();
        Should.Throw<BusinessException>(() => bore.SetCoordinates(32.1m, null))
            .Code.ShouldBe("WellStrap:Wells:CoordinatesIncomplete");
        Should.Throw<BusinessException>(() => bore.SetCoordinates(132.1m, -102m))
            .Code.ShouldBe("WellStrap:Wells:CoordinatesOutOfRange");
    }

    [Fact]
    public void State_is_stored_upper_case_and_must_be_two_letters()
    {
        var well = NewWell();
        well.SetState(" tx ");
        well.State.ShouldBe("TX");
        Should.Throw<BusinessException>(() => well.SetState("Texas"))
            .Code.ShouldBe("WellStrap:Wells:InvalidState");
        Should.Throw<BusinessException>(() => well.SetState("T1"));
    }
}
