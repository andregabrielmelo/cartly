using System.Globalization;

namespace Cartly.Web.Extensions;

/// <summary>
/// Strong ETags from an aggregate's version, and the version an <c>If-Match</c> header asks for
/// (ADRs 020 and 024).
/// </summary>
public static class EntityTags
{
    /// <summary>A version no aggregate has (versions start at 1), so it never matches.</summary>
    public const int Unmatchable = 0;

    public static string For(int version) =>
        $"\"{version.ToString(CultureInfo.InvariantCulture)}\"";

    public static void SetETag(this HttpResponse response, int version) =>
        response.Headers.ETag = For(version);

    /// <summary>
    /// The version <paramref name="ifMatch"/> names: <c>null</c> when it's absent or <c>*</c> (no
    /// precondition), and <see cref="Unmatchable"/> when it's weak or malformed, since If-Match
    /// uses strong comparison.
    /// </summary>
    public static int? ExpectedVersion(string? ifMatch)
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
        return
            int.TryParse(
                tag.AsSpan(1, tag.Length - 2),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var version
            )
            && version > 0
            ? version
            : Unmatchable;
    }
}
