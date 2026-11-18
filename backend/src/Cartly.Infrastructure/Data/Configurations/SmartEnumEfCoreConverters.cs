using Ardalis.SmartEnum;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Cartly.Infrastructure.Data.Configurations;

/// <summary>
/// Stores every domain SmartEnum by its <c>Name</c>, a readable and stable code, never by its
/// number (ADR 019). Registered for the whole model in
/// <see cref="ApplicationDatabaseContext"/>'s conventions, next to the Vogen converters.
/// </summary>
public static class SmartEnumEfCoreConverters
{
    public const int MaxNameLength = 32;

    public static ModelConfigurationBuilder AddSmartEnumConverters(
        this ModelConfigurationBuilder builder
    )
    {
        Register<Currency>(builder);
        Register<MeasurementUnit>(builder);
        Register<PriceBasis>(builder);
        Register<ListStatus>(builder);
        Register<ItemState>(builder);
        Register<ItemCategory>(builder);
        Register<ListRole>(builder);
        return builder;
    }

    private static void Register<TEnum>(ModelConfigurationBuilder builder)
        where TEnum : SmartEnum<TEnum> =>
        builder
            .Properties<TEnum>()
            .HaveConversion<SmartEnumNameConverter<TEnum>>()
            .HaveMaxLength(MaxNameLength);

    private sealed class SmartEnumNameConverter<TEnum>()
        : ValueConverter<TEnum, string>(
            value => value.Name,
            name => SmartEnum<TEnum>.FromName(name, false)
        )
        where TEnum : SmartEnum<TEnum>;
}
