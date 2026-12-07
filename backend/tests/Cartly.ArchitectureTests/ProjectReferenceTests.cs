using System.Xml.Linq;
using Xunit;

namespace Cartly.ArchitectureTests;

/// <summary>
/// Reads the <c>ProjectReference</c>s straight from each <c>src/*.csproj</c>. The compiled
/// assemblies only show references the code actually uses, so an unused but forbidden
/// reference (the first step of a layering violation) is only visible here.
/// </summary>
public class ProjectReferenceTests
{
    /// <summary>Which projects each project may reference. Dependencies point inward (ADR 001).</summary>
    private static readonly Dictionary<string, string[]> AllowedReferences = new()
    {
        ["Cartly.SharedKernel"] = [],
        ["Cartly.Core"] = ["Cartly.SharedKernel"],
        ["Cartly.UseCases"] = ["Cartly.Core", "Cartly.SharedKernel"],
        ["Cartly.Infrastructure"] = ["Cartly.Core", "Cartly.UseCases", "Cartly.SharedKernel"],
        // The composition root wires everything together.
        ["Cartly.Web"] =
        [
            "Cartly.Core",
            "Cartly.UseCases",
            "Cartly.Infrastructure",
            "Cartly.SharedKernel",
            "Cartly.ServiceDefaults",
        ],
        ["Cartly.ServiceDefaults"] = [],
        // Applies the migrations before the API starts: a host of its own, like Web.
        ["Cartly.MigrationService"] = ["Cartly.Infrastructure", "Cartly.ServiceDefaults"],
        // The production edge (ADR 033): a host of its own, in front of Web, never referencing it.
        ["Cartly.Gateway"] = ["Cartly.ServiceDefaults"],
        // Aspire project resources, for local orchestration only (ADR 002).
        ["Cartly.AppHost"] = ["Cartly.Web"],
    };

    public static TheoryData<string> SourceProjects()
    {
        var data = new TheoryData<string>();
        foreach (var project in FindSourceProjects().Keys.Order())
        {
            data.Add(project);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(SourceProjects))]
    public void Project_ReferencesOnlyAllowedProjects(string project)
    {
        Assert.True(
            AllowedReferences.TryGetValue(project, out var allowed),
            $"{project} is new: add it to {nameof(AllowedReferences)} with the projects it may reference."
        );

        var forbidden = ProjectReferencesOf(FindSourceProjects()[project]).Except(allowed).ToList();

        Assert.True(
            forbidden.Count == 0,
            $"{project} must not reference {string.Join(", ", forbidden)} (see ADR 001)."
        );
    }

    private static Dictionary<string, string> FindSourceProjects() =>
        Directory
            .GetFiles(
                Path.Combine(FindBackendDirectory(), "src"),
                "*.csproj",
                SearchOption.AllDirectories
            )
            .ToDictionary(path => Path.GetFileNameWithoutExtension(path)!, path => path);

    private static IEnumerable<string> ProjectReferencesOf(string csprojPath) =>
        XDocument
            .Load(csprojPath)
            .Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")!.Value.Replace('\\', '/'))
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>();

    internal static string FindBackendDirectory()
    {
        for (
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            directory is not null;
            directory = directory.Parent
        )
        {
            if (directory.GetFiles("*.slnx").Length > 0)
            {
                return directory.FullName;
            }
        }
        throw new InvalidOperationException(
            $"No .slnx file above {AppContext.BaseDirectory}; run the tests from the repository."
        );
    }
}
