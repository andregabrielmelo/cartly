using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace Cartly.ArchitectureTests;

/// <summary>
/// Inspects the compiled code: a layer may not use types from an outer layer or from a
/// framework that belongs to one (ADR 001). These catch dependencies that arrive
/// transitively, which <see cref="ProjectReferenceTests"/> can't see.
/// </summary>
public class LayerDependencyTests
{
    [Fact]
    public void RedakasSharedKernel_DependsOnlyOnItsDeclaredPackages()
    {
        // The package is shared across projects (ADR 041): besides the BCL it may use only Mediator
        // and Ardalis.Specification (its event dispatcher and read repository) and the logging
        // abstractions, and it must never know Cartly, or every project that uses it would inherit
        // them.
        // Assembly names, not package names: Mediator.Abstractions' assembly is "Mediator".
        string[] allowed =
        [
            "Mediator",
            "Ardalis.Specification",
            "Microsoft.Extensions.Logging.Abstractions",
        ];
        AssertReferencesOnlyTheBclAnd(typeof(Redakas.SharedKernel.EntityBase).Assembly, allowed);
    }

    [Fact]
    public void RedakasResults_DependsOnlyOnTheBcl() =>
        // The results are shared across projects too (ADR 041), and need nothing but the BCL.
        AssertReferencesOnlyTheBclAnd(typeof(Redakas.Results.Error).Assembly, []);

    private static void AssertReferencesOnlyTheBclAnd(Assembly assembly, string[] allowed)
    {
        var references = assembly
            .GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name =>
                !name.Equals("System", StringComparison.Ordinal)
                && !name.StartsWith("System.", StringComparison.Ordinal)
                && !name.Equals("netstandard", StringComparison.Ordinal)
                && !allowed.Contains(name, StringComparer.Ordinal)
            )
            .ToList();

        Assert.True(
            references.Count == 0,
            $"{assembly.GetName().Name} must reference only the BCL{(allowed.Length == 0 ? "" : " and " + string.Join(", ", allowed))}, but references {string.Join(", ", references)}."
        );
    }

    [Fact]
    public void Core_DependsOnNoOuterLayer() =>
        AssertNoDependencies(
            Layers.Core,
            Layers.UseCasesNamespace,
            Layers.InfrastructureNamespace,
            Layers.WebNamespace,
            "Microsoft.EntityFrameworkCore",
            "Microsoft.AspNetCore"
        );

    [Fact]
    public void Core_ThrowsInsteadOfReturningResults() =>
        // Value objects and aggregates throw (ADR 032, 045); results are for handlers.
        AssertNoDependencies(Layers.Core, "Redakas.Results");

    [Fact]
    public void UseCases_DependOnNeitherInfrastructureNorWeb() =>
        AssertNoDependencies(
            Layers.UseCases,
            Layers.InfrastructureNamespace,
            Layers.WebNamespace,
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "Microsoft.AspNetCore",
            "MailKit"
        );

    [Fact]
    public void Web_LeavesAspNetCoreIdentityToInfrastructure() =>
        // Accounts go through UseCases' IIdentityService (ADR 013); Web only issues JWTs.
        AssertNoDependencies(Layers.Web, "Microsoft.AspNetCore.Identity");

    [Fact]
    public void CoreAndUseCases_LogOnlyThroughTheAbstractions()
    {
        // Core and UseCases log through ILogger<T> (ADR 028). Choosing and building the providers
        // is Web's job, so they never touch Serilog, OpenTelemetry or a logger factory.
        string[] forbidden =
        [
            "Serilog",
            "OpenTelemetry",
            "Microsoft.Extensions.Logging.LoggerFactory",
            "Microsoft.Extensions.Logging.ILoggerFactory",
        ];
        AssertNoDependencies(Layers.Core, forbidden);
        AssertNoDependencies(Layers.UseCases, forbidden);
    }

    [Fact]
    public void Infrastructure_DoesNotDependOnWeb() =>
        AssertNoDependencies(Layers.Infrastructure, Layers.WebNamespace);

    [Fact]
    public void NoLayer_UsesMediatR()
    {
        // Mediator (martinothamar) is source-generated; MediatR would be a second dispatcher.
        foreach (var assembly in Layers.All)
        {
            AssertNoDependencies(assembly, "MediatR");
        }
    }

    private static void AssertNoDependencies(Assembly assembly, params string[] forbidden)
    {
        var result = Types
            .InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        Assert.True(
            result.IsSuccessful,
            $"{assembly.GetName().Name} must not depend on {string.Join(", ", forbidden)}. "
                + $"Offending types: {string.Join(", ", result.FailingTypeNames ?? [])}"
        );
    }
}
