namespace Cartly.UnitTests.Core.ValueObjects;

public class EmailAddressFrom
{
    [Fact]
    public void ReadsAValidAddress()
    {
        EmailAddress.From("ada@example.com").Address.ShouldBe("ada@example.com");
    }

    [Fact]
    public void ThrowsGivenAnInvalidAddressWithoutRepeatingIt()
    {
        Should
            .Throw<ArgumentException>(() => EmailAddress.From("not-an-email"))
            .Message.ShouldNotContain("not-an-email");
    }

    [Fact]
    public void ThrowsGivenNoAddress()
    {
        Should.Throw<ArgumentNullException>(() => EmailAddress.From(null!));
    }
}
