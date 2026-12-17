namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>
/// Building an address already known to be valid. <see cref="EmailAddressTryCreate"/> covers the
/// syntax in full; these check that each rule throws here too.
/// </summary>
public class EmailAddressCreate
{
    [Fact]
    public void ReadsAValidAddress()
    {
        EmailAddress.Create("ada@example.com").Address.ShouldBe("ada@example.com");
    }

    [Fact]
    public void DropsTheSpacesAroundTheAddress()
    {
        EmailAddress.Create(" ada@example.com ").Address.ShouldBe("ada@example.com");
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void ThrowsGivenNoAtSign(string address)
    {
        Should
            .Throw<ArgumentException>(() => EmailAddress.Create(address))
            .Message.ShouldStartWith("An email address must have an @.");
    }

    [Theory]
    [InlineData("@example.com")]
    [InlineData("ada..b@example.com")]
    public void ThrowsGivenNoValidLocalPart(string address)
    {
        Should
            .Throw<ArgumentException>(() => EmailAddress.Create(address))
            .Message.ShouldStartWith("The part before the @ is missing or invalid.");
    }

    [Fact]
    public void ThrowsGivenATooLongLocalPart()
    {
        var tooLong = new string('a', EmailAddress.MaxLocalPartLength + 1);

        Should
            .Throw<ArgumentException>(() => EmailAddress.Create($"{tooLong}@example.com"))
            .Message.ShouldStartWith("The part before the @ is missing or invalid.");
    }

    [Theory]
    [InlineData("ada@")]
    [InlineData("ada@localhost")]
    [InlineData("ada@bob@example.com")]
    public void ThrowsGivenNoValidDomain(string address)
    {
        Should
            .Throw<ArgumentException>(() => EmailAddress.Create(address))
            .Message.ShouldStartWith("The domain is missing or invalid.");
    }

    [Fact]
    public void ThrowsGivenATooLongAddress()
    {
        var address = $"ada@{new string('a', EmailAddress.MaxLength)}.com";

        Should
            .Throw<ArgumentException>(() => EmailAddress.Create(address))
            .Message.ShouldStartWith("An email address can't have more than 254 characters.");
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("ada@localhost")]
    public void LeavesTheAddressOutOfTheMessage(string address)
    {
        Should
            .Throw<ArgumentException>(() => EmailAddress.Create(address))
            .Message.ShouldNotContain(address);
    }

    [Fact]
    public void ThrowsGivenNoAddress()
    {
        Should.Throw<ArgumentNullException>(() => EmailAddress.Create(null!));
    }
}
