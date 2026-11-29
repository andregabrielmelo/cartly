using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Cartly.UseCases.Invitations;

/// <summary>
/// Makes and hashes invitation tokens (ADR 021): 32 random bytes, written as base64url so they
/// fit a link's fragment. Only the SHA-256 hash is stored; the token exists once, in the
/// response that creates the invitation. Plain BCL code with nothing external to swap, so it's a
/// static class, not a port.
/// </summary>
public static class InvitationTokens
{
    public const int TokenBytes = 32;

    /// <summary>A new token, and the hash to store for it.</summary>
    public static (string Token, byte[] Hash) New()
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        return (token, Hash(token));
    }

    /// <summary>The hash an invitation with <paramref name="token"/> was stored under.</summary>
    public static byte[] Hash(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        return SHA256.HashData(Encoding.UTF8.GetBytes(token));
    }
}
