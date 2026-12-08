using Shouldly;
using Volo.Abp;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Domain.Wells;

public class ApiNumberTests
{
    [Theory]
    [InlineData("42-501-12345", "4250112345")]
    [InlineData(" 42 501 12345 00 ", "425011234500")]
    [InlineData("42501123450001", "42501123450001")]
    public void Normalize_keeps_only_digits(string input, string expected)
    {
        ApiNumber.Normalize(input).ShouldBe(expected);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("42501123456")]
    [InlineData("4250112345000012")]
    public void Normalize_refuses_other_lengths(string input)
    {
        Should.Throw<BusinessException>(() => ApiNumber.Normalize(input))
            .Code.ShouldBe("WellStrap:Wells:InvalidApiNumber");
    }

    [Fact]
    public void Normalize_of_blank_is_null()
    {
        ApiNumber.Normalize("   ").ShouldBeNull();
        ApiNumber.Normalize(null).ShouldBeNull();
    }
}
