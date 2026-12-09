using Shouldly;
using WellheadDynamics.WellStrap.Gauging;
using Xunit;

namespace WellheadDynamics.WellStrap.Domain.Gauging;

public class WellTestMathTests
{
    [Fact]
    public void A_24_hour_test_gives_its_volumes_as_rates()
    {
        WellTestMath.Rates(24, 4.2m, 12, 9, null).ShouldBe(new TestRates(4.2m, 12, 9));
    }

    [Fact]
    public void A_6_hour_test_is_scaled_to_a_day()
    {
        WellTestMath.Rates(6, 4.5m, 1.6m, 40, 25).ShouldBe(new TestRates(18.00m, 6.40m, 60.00m));
    }

    [Fact]
    public void A_test_longer_than_a_day_is_scaled_down()
    {
        WellTestMath.Rates(48, 30, 10, 100, null).ShouldBe(new TestRates(15, 5, 50));
    }

    [Fact]
    public void Gas_injected_is_taken_off_and_never_goes_below_zero()
    {
        WellTestMath.Rates(24, 0, 0, 40, 25).Gas.ShouldBe(15);
        WellTestMath.Rates(24, 0, 0, 40, 40).Gas.ShouldBe(0);
        WellTestMath.Rates(12, 0, 0, 40, 55).Gas.ShouldBe(0);
        WellTestMath.Rates(12, 0, 0, null, 55).Gas.ShouldBe(0);
    }

    [Fact]
    public void A_product_with_no_volume_has_a_zero_rate()
    {
        WellTestMath.Rates(6, 4.5m, null, null, null).ShouldBe(new TestRates(18, 0, 0));
    }

    [Fact]
    public void Rates_round_to_the_hundredth()
    {
        // 1 barrel over 7 hours is 3.428...; 0.5 over 7 is 1.714...; 1.005 over 24 is itself.
        WellTestMath.Rates(7, 1, 0.5m, 0, null).ShouldBe(new TestRates(3.43m, 1.71m, 0));
        WellTestMath.Rates(24, 1.005m, 0, 0, null).Oil.ShouldBe(1.01m);
    }
}
