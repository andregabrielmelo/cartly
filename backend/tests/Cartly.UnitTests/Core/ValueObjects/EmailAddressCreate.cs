namespace Cartly.UnitTests.Core.ValueObjects;

public class EmailAddressCreate
{
    [Fact]
    public void ReadsAValidAddress()
    {
        EmailAddress.Create("ada@example.com").Address.ShouldBe("ada@example.com");
    }

    [Fact]
    public void ThrowsGivenAnInvalidAddressWithoutRepeatingIt()
    {
        Should
            .Throw<ArgumentException>(() => EmailAddress.Create("not-an-email"))
            .Message.ShouldNotContain("not-an-email");
    }

    [Fact]
    public void ThrowsGivenNoAddress()
    {
        Should.Throw<ArgumentNullException>(() => EmailAddress.Create(null!));
    }
}
