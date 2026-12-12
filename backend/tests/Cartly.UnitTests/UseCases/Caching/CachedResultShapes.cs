using Cartly.UseCases.Caching;
using Mediator;

namespace Cartly.UnitTests.UseCases.Caching;

/// <summary>
/// A cached <c>Result&lt;T&gt;</c> is read back by <c>[JsonUnion]</c>'s structural classifier, which
/// tells a <c>T</c> from an <see cref="Error"/> by their JSON property names. A cached value with
/// a property named like one of <see cref="Error"/>'s could be read back as an error (ADR 017).
/// </summary>
public class CachedResultShapes
{
    private static readonly string[] ErrorPropertyNames = typeof(Error)
        .GetProperties()
        .Select(property => property.Name)
        .ToArray();

    public static TheoryData<Type> CachedValueTypes() =>
        [
            .. typeof(ICacheable)
                .Assembly.GetTypes()
                .Where(type => type.IsClass && typeof(ICacheable).IsAssignableFrom(type))
                .SelectMany(type => type.GetInterfaces())
                .Where(contract =>
                    contract.IsGenericType
                    && contract.GetGenericTypeDefinition() == typeof(IQuery<>)
                )
                .Select(contract => contract.GetGenericArguments()[0])
                .Where(response =>
                    response.IsGenericType
                    && response.GetGenericTypeDefinition() == typeof(Result<>)
                )
                .Select(response => response.GetGenericArguments()[0])
                .Distinct(),
        ];

    [Fact]
    public void FindsTheCachedQueries() => CachedValueTypes().Count.ShouldBeGreaterThan(0);

    [Theory]
    [MemberData(nameof(CachedValueTypes))]
    public void NoCachedValueHasAPropertyNamedLikeAnErrors(Type valueType)
    {
        ArgumentNullException.ThrowIfNull(valueType);

        valueType
            .GetProperties()
            .Select(property => property.Name)
            .Intersect(ErrorPropertyNames, StringComparer.OrdinalIgnoreCase)
            .ShouldBeEmpty(
                $"{valueType.Name} would look like an Error to the cache's JSON classifier; rename the property (ADR 017)."
            );
    }
}
