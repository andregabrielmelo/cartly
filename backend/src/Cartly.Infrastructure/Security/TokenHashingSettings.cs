using System.Text;

namespace Cartly.Infrastructure.Security;

/// <summary>
/// The key <see cref="HmacTokenHasher"/> hashes secret tokens with (ADR 021), validated at
/// startup.
/// </summary>
public sealed class TokenHashingSettings
{
    public const string SectionName = "TokenHashing";

    /// <summary>HMAC-SHA256 wants a key at least as long as its output.</summary>
    public const int MinimumKeyBytes = 32;

    /// <summary>
    /// A secret: keep it out of files. Changing it makes every open invitation unusable.
    /// </summary>
    public string Key { get; set; } = string.Empty;

    public bool IsValid => Encoding.UTF8.GetByteCount(Key) >= MinimumKeyBytes;
}
