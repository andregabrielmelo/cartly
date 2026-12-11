using System.Security.Cryptography;
using System.Text;
using Cartly.UseCases.Interfaces;
using Microsoft.Extensions.Options;

namespace Cartly.Infrastructure.Security;

/// <summary>
/// HMAC-SHA256 of the token's UTF-8 bytes under <see cref="TokenHashingSettings.Key"/>. Tokens
/// are 256 random bits, so no salt or slow hash is needed: there's nothing to precompute or guess.
/// </summary>
public sealed class HmacTokenHasher(IOptions<TokenHashingSettings> settings) : ITokenHasher
{
    private readonly byte[] _key = Encoding.UTF8.GetBytes(settings.Value.Key);

    public byte[] Hash(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(token));
    }
}
