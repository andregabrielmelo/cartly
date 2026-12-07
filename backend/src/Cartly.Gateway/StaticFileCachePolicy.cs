using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;

namespace Cartly.Gateway;

/// <summary>
/// <c>Cache-Control</c> for the Angular app's files. The bundles Angular names after their content
/// hash (<c>main-2SNRQ5G3.js</c>, <c>chunk-8aTy2qq-.js</c>, <c>styles-WQD25A7B.css</c>) never
/// change under their name, so browsers keep them a year; everything else (<c>index.html</c>, the
/// app's routes, <c>favicon.svg</c>, <c>theme-init.js</c>) revalidates, so a deploy shows at once.
/// </summary>
public static partial class StaticFileCachePolicy
{
    public const string Immutable = "public, max-age=31536000, immutable";

    public const string Revalidate = "no-cache";

    public static void Apply(StaticFileResponseContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var path = context.Context.Request.Path.Value ?? string.Empty;
        context.Context.Response.Headers.CacheControl = HashedBundle().IsMatch(path)
            ? Immutable
            : Revalidate;
    }

    // A new kind of hashed file (fonts, media/) stays no-cache until it's listed here.
    [GeneratedRegex(@"^/(main|chunk|polyfills|styles)-[A-Za-z0-9_-]{8}\.(js|css)$")]
    private static partial Regex HashedBundle();
}
