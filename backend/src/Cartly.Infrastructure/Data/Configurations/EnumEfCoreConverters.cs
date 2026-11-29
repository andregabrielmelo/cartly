using Ardalis.SmartEnum;
using Cartly.Core.Enumerations;
using Cartly.Core.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Cartly.Infrastructure.Data.Configurations;

/// <summary>
/// Stores every domain enum and SmartEnum by its name, a readable and stable code, never by its
/// number (ADR 019): reordering or renumbering values never changes stored data. Registered for
/// the whole model in <see cref="ApplicationDatabaseContext"/>'s conventions, next to the Vogen
/// converters.
/// </summary>
public static class EnumEfCoreConverters
{
    public static ModelConfigurationBuilder AddEnumConverters(
        this ModelConfigurationBuilder builder
    )
    {
        RegisterSmartEnum<Currency>(builder);
        RegisterSmartEnum<MeasurementUnit>(builder);
        return builder;
    }

    // Also covers the nullable TEnum? properties.
    private static void RegisterEnum<TEnum>(ModelConfigurationBuilder builder)
        where TEnum : struct, Enum =>
        builder
            .Properties<TEnum>()
            .HaveConversion<string>()
            .HaveMaxLength(DataSchemaConstants.DefaultEnumNameLength);

    private static void RegisterSmartEnum<TEnum>(ModelConfigurationBuilder builder)
        where TEnum : SmartEnum<TEnum> =>
        builder
            .Properties<TEnum>()
            .HaveConversion<SmartEnumNameConverter<TEnum>>()
            .HaveMaxLength(DataSchemaConstants.DefaultEnumNameLength);

    private sealed class SmartEnumNameConverter<TEnum>()
        : ValueConverter<TEnum, string>(
            value => value.Name,
            name => SmartEnum<TEnum>.FromName(name, false)
        )
        where TEnum : SmartEnum<TEnum>;
}
