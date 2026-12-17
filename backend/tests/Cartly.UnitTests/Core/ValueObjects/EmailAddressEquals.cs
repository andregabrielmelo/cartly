namespace Cartly.UnitTests.Core.ValueObjects;

public class EmailAddressEquals
{
    private static readonly EmailAddress Ada = EmailAddress.Create("ada@example.com");

    [Fact]
    public void IgnoresCase()
    {
        var typedDifferently = EmailAddress.Create("ADA@Example.com");

        typedDifferently.ShouldBe(Ada);
        typedDifferently.GetHashCode().ShouldBe(Ada.GetHashCode());
    }

    [Theory]
    [InlineData("eve@example.com")]
    [InlineData("ada@example.org")]
    [InlineData("ada+lists@example.com")]
    [InlineData("a.da@example.com")]
    public void TellsMailboxesApart(string other)
    {
        EmailAddress.Create(other).ShouldNotBe(Ada);
    }
}
