using System.Text.RegularExpressions;
using Xunit;

namespace Cartly.ArchitectureTests;

/// <summary>
/// Code style rules no analyzer covers, checked by reading the C# sources under <c>src/</c>
/// and <c>tests/</c> (AGENTS.md, section 11).
/// </summary>
public partial class CodeStyleTests
{
    // Folders never read: build output (it can nest itself deeply), dependencies, and generated
    // migrations.
    private static readonly HashSet<string> SkippedDirectories = new(StringComparer.Ordinal)
    {
        "bin",
        "obj",
        "node_modules",
        "Migrations",
    };

    /// <summary>
    /// No empty property pattern used to null-check and capture a value: a null check is
    /// written out with <c>is null</c> / <c>is not null</c> (AGENTS.md, section 11).
    /// </summary>
    [Fact]
    public void Sources_DoNotCaptureWithEmptyPropertyPatterns()
    {
        var backend = ProjectReferenceTests.FindBackendDirectory();
        var offenders = new List<string>();

        foreach (var root in new[] { "src", "tests" })
        {
            foreach (var file in SourceFiles(Path.Combine(backend, root)))
            {
                if (Path.GetFileName(file) == $"{nameof(CodeStyleTests)}.cs")
                {
                    continue;
                }
                var text = File.ReadAllText(file);
                foreach (Match match in EmptyPropertyPatternCapture().Matches(text))
                {
                    var line = text.AsSpan(0, match.Index).Count('\n') + 1;
                    offenders.Add($"{Path.GetRelativePath(backend, file)}:{line}");
                }
            }
        }

        Assert.True(
            offenders.Count == 0,
            "Null-check explicitly (is null / is not null) instead of capturing with an empty "
                + "property pattern (AGENTS.md, section 11): "
                + string.Join(", ", offenders)
        );
    }

    private static IEnumerable<string> SourceFiles(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*.cs"))
        {
            yield return file;
        }
        foreach (var child in Directory.EnumerateDirectories(directory))
        {
            if (SkippedDirectories.Contains(Path.GetFileName(child)))
            {
                continue;
            }
            foreach (var file in SourceFiles(child))
            {
                yield return file;
            }
        }
    }

    // "is {} name", "is not {} name", or a nested "Property: {} name".
    [GeneratedRegex(@"(?:\bis(?:\s+not)?|:)\s*\{\s*\}\s*@?[A-Za-z_]")]
    private static partial Regex EmptyPropertyPatternCapture();
}
