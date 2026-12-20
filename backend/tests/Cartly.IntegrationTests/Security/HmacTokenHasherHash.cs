using System.Security.Cryptography;
using System.Text;
using Cartly.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace Cartly.IntegrationTests.Security;

/// <summary>No container: the hasher only needs its key.</summary>
public class HmacTokenHasherHash
{
    private static HmacTokenHasher WithKey(string key) =>
        new(Options.Create(new TokenHashingSettings { Key = key }));

    private static readonly string Key = Convert.ToBase64String(
        RandomNumberGenerator.GetBytes(TokenHashingSettings.MinimumKeyBytes)
    );

    [Fact]
    public void GivesTheSame32ByteHashForTheSameTokenAndKey()
    {
        var hash = WithKey(Key).Hash("token");

        hash.Length.ShouldBe(32);
        WithKey(Key).Hash("token").ShouldBe(hash);
    }

    [Fact]
    public void GivesADifferentHashForADifferentToken()
    {
        WithKey(Key).Hash("token").ShouldNotBe(WithKey(Key).Hash("other token"));
    }

    [Fact]
    public void GivesADifferentHashUnderADifferentKey()
    {
        var otherKey = Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(TokenHashingSettings.MinimumKeyBytes)
        );

        WithKey(Key).Hash("token").ShouldNotBe(WithKey(otherKey).Hash("token"));
    }

    [Fact]
    public void IsNotThePlainSha256OfTheToken()
    {
        // Without the key, a copy of the database can't be checked against tokens found elsewhere.
        WithKey(Key).Hash("token").ShouldNotBe(SHA256.HashData(Encoding.UTF8.GetBytes("token")));
    }

    [Fact]
    public void RefusesANullToken()
    {
        Should.Throw<ArgumentNullException>(() => WithKey(Key).Hash(null!));
    }
}
