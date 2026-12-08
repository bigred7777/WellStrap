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

    [Fact]
    public void A_wellbore_can_name_another_wellbore_of_the_same_well_as_its_parent()
    {
        var well = NewWell();
        var first = well.Wellbores.Single();
        var second = well.AddWellbore(Guid.NewGuid());

        well.SetWellboreParent(second.Id, first.Id);
        second.ParentWellboreId.ShouldBe(first.Id);

        well.SetWellboreParent(second.Id, null);
        second.ParentWellboreId.ShouldBeNull();
    }

    [Fact]
    public void A_wellbore_cannot_be_its_own_parent()
    {
        var well = NewWell();
        var id = well.Wellbores.Single().Id;
        Should.Throw<BusinessException>(() => well.SetWellboreParent(id, id)).Code.ShouldBe("WellStrap:Wellbores:ParentIsItself");
    }

    [Fact]
    public void A_parent_from_another_well_is_refused()
    {
        var well = NewWell();
        var other = NewWell();
        Should.Throw<BusinessException>(() => well.SetWellboreParent(well.Wellbores.Single().Id, other.Wellbores.Single().Id))
            .Code.ShouldBe("WellStrap:Wellbores:ParentNotInThisWell");
    }

    [Fact]
    public void A_parent_chain_that_loops_is_refused()
    {
        var well = NewWell();
        var first = well.Wellbores.Single();
        var second = well.AddWellbore(Guid.NewGuid());
        var third = well.AddWellbore(Guid.NewGuid());
        well.SetWellboreParent(second.Id, first.Id);
        well.SetWellboreParent(third.Id, second.Id);

        Should.Throw<BusinessException>(() => well.SetWellboreParent(first.Id, second.Id)).Code.ShouldBe("WellStrap:Wellbores:ParentLoop");
        Should.Throw<BusinessException>(() => well.SetWellboreParent(first.Id, third.Id)).Code.ShouldBe("WellStrap:Wellbores:ParentLoop");
        first.ParentWellboreId.ShouldBeNull();

        // A second sidetrack off the same parent is not a loop.
        var fourth = well.AddWellbore(Guid.NewGuid());
        well.SetWellboreParent(fourth.Id, first.Id);
        fourth.ParentWellboreId.ShouldBe(first.Id);
    }

    [Fact]
    public void Removing_a_wellbore_that_others_are_sidetracked_from_is_refused()
    {
        var well = NewWell();
        var first = well.Wellbores.Single();
        var second = well.AddWellbore(Guid.NewGuid());
        well.SetWellboreParent(second.Id, first.Id);

        Should.Throw<BusinessException>(() => well.RemoveWellbore(first.Id)).Code.ShouldBe("WellStrap:Wellbores:HasSidetracks");

        well.RemoveWellbore(second.Id);
        well.Wellbores.Single().ShouldBe(first);
    }
}
