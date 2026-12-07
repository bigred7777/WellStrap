using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenants;

public class ConnectionStringMaskerTests
{
    [Theory]
    [InlineData("Server=db1;Database=Acme;User Id=ws;Password=s3cret;")]
    [InlineData("Server=db1;Database=Acme;Uid=ws;Pwd=s3cret")]
    public void Mask_hides_the_password_and_keeps_the_server(string input)
    {
        var masked = ConnectionStringMasker.Mask(input);
        masked.ShouldNotContain("s3cret");
        masked.ShouldContain("****");
        masked.ShouldContain("db1");
    }

    [Fact]
    public void Mask_of_null_is_empty() => ConnectionStringMasker.Mask(null).ShouldBe("");

    [Fact]
    public void Mask_of_garbage_reveals_nothing() => ConnectionStringMasker.Mask("=;=s3cret").ShouldBe("****");

    [Fact]
    public void Mask_without_a_password_keeps_the_text()
        => ConnectionStringMasker.Mask("Data Source=x.db").ShouldContain("x.db");
}
