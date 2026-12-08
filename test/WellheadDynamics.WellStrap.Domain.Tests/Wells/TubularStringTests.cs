using System;
using System.Linq;
using Shouldly;
using Volo.Abp;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Domain.Wells;

public class TubularStringTests
{
    private static readonly Guid Type = Guid.NewGuid();

    private static TubularString NewString(decimal topDepth = 0, StringKind kind = StringKind.Casing) => new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), kind is StringKind.Tubing or StringKind.Rods ? Guid.NewGuid() : null,
        Guid.NewGuid(), kind, new DateOnly(2026, 5, 10), topDepth, null);

    private static ComponentValues Row(decimal length) => new(Type, 1, length);

    [Fact]
    public void Depths_run_from_the_top_depth_through_the_lengths()
    {
        var s = NewString();
        s.AddComponent(Guid.NewGuid(), Row(4200.00m));
        s.AddComponent(Guid.NewGuid(), Row(1.50m));
        s.AddComponent(Guid.NewGuid(), Row(40.25m));

        s.ComputeDepths().Select(x => (x.Top, x.Bottom)).ShouldBe(new[]
        {
            (0m, 4200.00m), (4200.00m, 4201.50m), (4201.50m, 4241.75m)
        });
        s.BottomDepth.ShouldBe(4241.75m);
    }

    [Fact]
    public void A_liner_starts_at_its_top_depth()
    {
        var s = NewString(8100, StringKind.Liner);
        s.AddComponent(Guid.NewGuid(), Row(2400));

        s.ComputeDepths().Single().ShouldBe(new ComponentDepth(s.Components.Single().Id, 8100, 10500));
    }

    [Fact]
    public void A_zero_length_component_has_equal_top_and_bottom()
    {
        var s = NewString();
        s.AddComponent(Guid.NewGuid(), Row(500));
        var baffle = s.AddComponent(Guid.NewGuid(), Row(0));
        s.AddComponent(Guid.NewGuid(), Row(40));

        var depths = s.ComputeDepths();
        depths.Single(x => x.ComponentId == baffle.Id).ShouldBe(new ComponentDepth(baffle.Id, 500, 500));
        depths.Last().Top.ShouldBe(500);
    }

    [Fact]
    public void A_string_with_no_components_has_no_bottom_depth()
    {
        NewString().BottomDepth.ShouldBeNull();
        NewString().ComputeDepths().ShouldBeEmpty();
    }

    [Fact]
    public void Adding_at_a_sequence_pushes_the_rest_down()
    {
        var s = NewString();
        var a = s.AddComponent(Guid.NewGuid(), Row(100));
        var b = s.AddComponent(Guid.NewGuid(), Row(200));
        var inserted = s.AddComponent(Guid.NewGuid(), Row(5), atSequence: 2);

        (a.Sequence, inserted.Sequence, b.Sequence).ShouldBe((1, 2, 3));
        s.ComputeDepths().Select(x => x.Top).ShouldBe(new[] { 0m, 100m, 105m });
        Should.Throw<BusinessException>(() => s.AddComponent(Guid.NewGuid(), Row(1), atSequence: 9))
            .Code.ShouldBe("WellStrap:Strings:InvalidSequence");
    }

    [Fact]
    public void Moving_a_component_renumbers_without_gaps_and_moves_depths()
    {
        var s = NewString();
        var a = s.AddComponent(Guid.NewGuid(), Row(100));
        var b = s.AddComponent(Guid.NewGuid(), Row(200));
        var c = s.AddComponent(Guid.NewGuid(), Row(300));

        s.MoveComponent(c.Id, 1);

        (c.Sequence, a.Sequence, b.Sequence).ShouldBe((1, 2, 3));
        s.ComputeDepths().Select(x => (x.ComponentId, x.Top)).ShouldBe(new[] { (c.Id, 0m), (a.Id, 300m), (b.Id, 400m) });

        s.MoveComponent(c.Id, 3);
        s.Components.OrderBy(x => x.Sequence).Select(x => x.Id).ShouldBe(new[] { a.Id, b.Id, c.Id });
        s.Components.Select(x => x.Sequence).OrderBy(x => x).ShouldBe(new[] { 1, 2, 3 });
    }

    [Fact]
    public void Removing_a_component_closes_the_gap()
    {
        var s = NewString();
        var a = s.AddComponent(Guid.NewGuid(), Row(100));
        var b = s.AddComponent(Guid.NewGuid(), Row(200));
        var c = s.AddComponent(Guid.NewGuid(), Row(300));

        s.RemoveComponent(b.Id);

        (a.Sequence, c.Sequence).ShouldBe((1, 2));
        s.BottomDepth.ShouldBe(400);
    }

    [Fact]
    public void Inside_diameter_must_be_smaller_than_outside()
    {
        var s = NewString();
        Should.Throw<BusinessException>(() => s.AddComponent(Guid.NewGuid(), new ComponentValues(Type, 1, 100, 5.5m, 5.5m)))
            .Code.ShouldBe("WellStrap:Strings:InsideDiameterNotSmaller");
        s.AddComponent(Guid.NewGuid(), new ComponentValues(Type, 1, 100, 5.5m, 4.892m));
        s.AddComponent(Guid.NewGuid(), new ComponentValues(Type, 1, 100, null, 4.892m));
        Should.Throw<BusinessException>(() => s.AddComponent(Guid.NewGuid(), new ComponentValues(Type, 1, 100, 61m)))
            .Code.ShouldBe("WellStrap:Detail:InvalidDiameter");
    }

    [Fact]
    public void Quantity_below_one_and_negative_length_are_refused()
    {
        var s = NewString();
        Should.Throw<BusinessException>(() => s.AddComponent(Guid.NewGuid(), new ComponentValues(Type, 0, 100)))
            .Code.ShouldBe("WellStrap:Strings:InvalidQuantity");
        Should.Throw<BusinessException>(() => s.AddComponent(Guid.NewGuid(), Row(-1)))
            .Code.ShouldBe("WellStrap:Strings:InvalidLength");
        s.Components.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("2026-05-09", false)]
    [InlineData("2026-05-10", true)]
    [InlineData("2026-08-01", true)]
    [InlineData("2026-09-14", true)]
    [InlineData("2026-09-15", false)]
    public void In_the_hole_from_the_run_date_until_the_day_before_it_was_pulled(string date, bool expected)
    {
        var s = NewString();
        s.SetDates(new DateOnly(2026, 5, 10), new DateOnly(2026, 9, 15));

        s.IsInHoleOn(DateOnly.Parse(date)).ShouldBe(expected);
    }

    [Fact]
    public void A_string_never_pulled_is_in_the_hole_from_its_run_date_on()
    {
        var s = NewString();
        s.IsInHoleOn(new DateOnly(2030, 1, 1)).ShouldBeTrue();
        s.IsInHoleOn(new DateOnly(2026, 5, 9)).ShouldBeFalse();
    }
}
