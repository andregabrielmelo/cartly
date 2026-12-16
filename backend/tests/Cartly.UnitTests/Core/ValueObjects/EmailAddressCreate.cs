namespace Cartly.UnitTests.Core.ValueObjects;

public class EmailAddressCreate
{
    [Fact]
    public void SplitsTheLocalPartFromTheDomain()
    {
        var email = EmailAddress.Create("ada@mail.example.com").ShouldSucceed();

        email.LocalPart.ShouldBe("ada");
        email.Domain.ShouldBe("mail.example.com");
        email.Address.ShouldBe("ada@mail.example.com");
        email.ToString().ShouldBe("ada@mail.example.com");
    }

    [Fact]
    public void KeepsTheLocalPartAsTypedAndLowerCasesTheDomain()
    {
        EmailAddress
            .Create("Ada.Lovelace+Lists@Example.COM")
            .ShouldSucceed()
            .Address.ShouldBe("Ada.Lovelace+Lists@example.com");
    }

    [Fact]
    public void DropsTheSpacesAroundTheAddress()
    {
        EmailAddress
            .Create(" ada@example.com ")
            .ShouldSucceed()
            .Address.ShouldBe("ada@example.com");
    }

    [Theory]
    [InlineData("a@b.co")]
    [InlineData("o'brien@example.com")]
    [InlineData("!#$%&'*+/=?^_`{|}~-@example.com")]
    [InlineData("ada@my-shop.com.br")]
    [InlineData("ada@1and1.com")]
    [InlineData("ada@xn--exmple-cua.com")]
    [InlineData("ada@example.xn--p1ai")]
    public void AcceptsWhatMailServersDo(string address)
    {
        EmailAddress.Create(address).ShouldSucceed().Address.ShouldBe(address);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("@example.com")]
    [InlineData("ada@")]
    [InlineData("ada@@example.com")]
    [InlineData("ada@bob@example.com")]
    [InlineData("<ada@example.com")]
    [InlineData("ada,bob@example.com")]
    [InlineData("a b@example.com")]
    [InlineData(".ada@example.com")]
    [InlineData("ada.@example.com")]
    [InlineData("ada..b@example.com")]
    [InlineData("ada@example.com\r\nBcc: eve@example.com")]
    [InlineData("ada\n@example.com")]
    public void RejectsAMalformedLocalPartOrNone(string? address)
    {
        EmailAddress.Create(address).ShouldFailWith(ErrorType.Invalid);
    }

    [Theory]
    [InlineData("ada@localhost")]
    [InlineData("ada@example..com")]
    [InlineData("ada@.example.com")]
    [InlineData("ada@example.com.")]
    [InlineData("ada@-example.com")]
    [InlineData("ada@example-.com")]
    [InlineData("ada@my_shop.com")]
    [InlineData("ada@127.0.0.1")]
    public void RejectsADomainThatIsNoFullName(string address)
    {
        EmailAddress.Create(address).ShouldFailWith(ErrorType.Invalid);
    }

    [Theory]
    [InlineData("\"ada lovelace\"@example.com")]
    [InlineData("ada(work)@example.com")]
    [InlineData("ada@[192.0.2.1]")]
    [InlineData("adã@example.com")]
    [InlineData("ada@exämple.com")]
    public void RejectsTheSyntaxItLeavesOut(string address)
    {
        EmailAddress.Create(address).ShouldFailWith(ErrorType.Invalid);
    }

    [Fact]
    public void LimitsTheLocalPart()
    {
        var longest = new string('a', EmailAddress.MaxLocalPartLength);

        EmailAddress.Create($"{longest}@example.com").ShouldSucceed();
        EmailAddress.Create($"a{longest}@example.com").ShouldFailWith(ErrorType.Invalid);
    }

    [Fact]
    public void LimitsALabelOfTheDomain()
    {
        var longest = new string('a', 63);

        EmailAddress.Create($"ada@{longest}.com").ShouldSucceed();
        EmailAddress.Create($"ada@a{longest}.com").ShouldFailWith(ErrorType.Invalid);
    }

    [Fact]
    public void LimitsTheWholeAddress()
    {
        // 64 + 1 + 3 * 60 + 9 = 254.
        var label = new string('b', 59);
        var domain = $"{label}.{label}.{label}.{new string('c', 5)}.com";
        var longest = $"{new string('a', EmailAddress.MaxLocalPartLength)}@{domain}";
        longest.Length.ShouldBe(EmailAddress.MaxLength);

        EmailAddress.Create(longest).ShouldSucceed();
        EmailAddress.Create($"{longest}m").ShouldFailWith(ErrorType.Invalid);
    }
}
