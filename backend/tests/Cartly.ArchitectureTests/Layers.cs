using System.Reflection;

namespace Cartly.ArchitectureTests;

/// <summary>The solution's layers, as compiled assemblies and as namespace prefixes.</summary>
internal static class Layers
{
    public const string SharedKernelNamespace = "Cartly.SharedKernel";
    public const string CoreNamespace = "Cartly.Core";
    public const string UseCasesNamespace = "Cartly.UseCases";
    public const string InfrastructureNamespace = "Cartly.Infrastructure";
    public const string WebNamespace = "Cartly.Web";

    public static readonly Assembly SharedKernel = typeof(SharedKernel.EntityBase).Assembly;
    public static readonly Assembly Core = typeof(Core.Aggregates.UserAggregate.User).Assembly;
    public static readonly Assembly UseCases = typeof(UseCases.PagedResult<>).Assembly;
    public static readonly Assembly Infrastructure =
        typeof(Infrastructure.InfrastructureServiceExtensions).Assembly;
    public static readonly Assembly Web = typeof(Program).Assembly;

    public static readonly Assembly[] All = [SharedKernel, Core, UseCases, Infrastructure, Web];
}
