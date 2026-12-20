namespace Cartly.UnitTests.Core.ValueObjects;

/// <summary>What counts as an email address, as <see cref="EmailAddress.Create"/> checks it too.</summary>
public class EmailAddressTryCreate
{
    [Fact]
    public void SplitsTheLocalPartFromTheDomain()
    {
        EmailAddress.TryCreate("ada@mail.example.com", out var email).ShouldBeTrue();

        email.LocalPart.ShouldBe("ada");
        email.Domain.ShouldBe("mail.example.com");
        email.Address.ShouldBe("ada@mail.example.com");
        email.ToString().ShouldBe("ada@mail.example.com");
    }

    [Fact]
    public void KeepsTheLocalPartAsTypedAndLowerCasesTheDomain()
    {
        EmailAddress.TryCreate("Ada.Lovelace+Lists@Example.COM", out var email).ShouldBeTrue();

        email.Address.ShouldBe("Ada.Lovelace+Lists@example.com");
    }

    [Fact]
    public void DropsTheSpacesAroundTheAddress()
    {
        EmailAddress.TryCreate(" ada@example.com ", out var email).ShouldBeTrue();

        email.Address.ShouldBe("ada@example.com");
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
        EmailAddress.TryCreate(address, out var email).ShouldBeTrue();

        email.Address.ShouldBe(address);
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
        EmailAddress.TryCreate(address, out _).ShouldBeFalse();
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
        EmailAddress.TryCreate(address, out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("\"ada lovelace\"@example.com")]
    [InlineData("ada(work)@example.com")]
    [InlineData("ada@[192.0.2.1]")]
    [InlineData("adã@example.com")]
    [InlineData("ada@exämple.com")]
    public void RejectsTheSyntaxItLeavesOut(string address)
    {
        EmailAddress.TryCreate(address, out _).ShouldBeFalse();
    }

    [Fact]
    public void LimitsTheLocalPart()
    {
        var longest = new string('a', EmailAddress.MaxLocalPartLength);

        EmailAddress.TryCreate($"{longest}@example.com", out _).ShouldBeTrue();
        EmailAddress.TryCreate($"a{longest}@example.com", out _).ShouldBeFalse();
    }

    [Fact]
    public void LimitsALabelOfTheDomain()
    {
        var longest = new string('a', 63);

        EmailAddress.TryCreate($"ada@{longest}.com", out _).ShouldBeTrue();
        EmailAddress.TryCreate($"ada@a{longest}.com", out _).ShouldBeFalse();
    }

    [Fact]
    public void LimitsTheWholeAddress()
    {
        // 64 + 1 + 3 * 60 + 9 = 254.
        var label = new string('b', 59);
        var domain = $"{label}.{label}.{label}.{new string('c', 5)}.com";
        var longest = $"{new string('a', EmailAddress.MaxLocalPartLength)}@{domain}";
        longest.Length.ShouldBe(EmailAddress.MaxLength);

        EmailAddress.TryCreate(longest, out _).ShouldBeTrue();
        EmailAddress.TryCreate($"{longest}m", out _).ShouldBeFalse();
    }
}
