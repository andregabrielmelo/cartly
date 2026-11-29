using System.Globalization;

namespace Cartly.Web.Extensions;

/// <summary>
/// Strong ETags from a row version, and the version an <c>If-Match</c> header asks for (ADR 020).
/// </summary>
public static class EntityTags
{
    /// <summary>A version no row has (Postgres never assigns transaction id 0), so it never matches.</summary>
    public const uint Unmatchable = 0;

    public static string For(uint version) =>
        $"\"{version.ToString(CultureInfo.InvariantCulture)}\"";

    public static void SetETag(this HttpResponse response, uint version) =>
        response.Headers.ETag = For(version);

    /// <summary>
    /// The version <paramref name="ifMatch"/> names: <c>null</c> when it's absent or <c>*</c> (no
    /// precondition), and <see cref="Unmatchable"/> when it's weak or malformed, since If-Match
    /// uses strong comparison.
    /// </summary>
    public static uint? ExpectedVersion(string? ifMatch)
    {
        if (string.IsNullOrWhiteSpace(ifMatch) || ifMatch.Trim() == "*")
        {
            return null;
        }
        var tag = ifMatch.Trim();
        if (tag.Length < 3 || tag[0] != '"' || tag[^1] != '"')
        {
            return Unmatchable;
        }
        return uint.TryParse(
            tag.AsSpan(1, tag.Length - 2),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var version
        )
            ? version
            : Unmatchable;
    }
}
