using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.Caching.Hybrid;

namespace Cartly.UseCases.Caching;

// Spike: inside the namespace, so it wins over the global Ardalis.Result using.
using Cartly.SharedKernel.Results;

/// <summary>
/// HybridCache's serializer for <see cref="Result{T}"/>. System.Text.Json can't read a union back
/// when its value and <see cref="Error"/> are both JSON objects, and only a successful result is
/// ever cached (<c>CachingBehavior</c>), so this stores the value alone and reads it back as a
/// success.
/// </summary>
public sealed class ResultCacheSerializerFactory : IHybridCacheSerializerFactory
{
    public bool TryCreateSerializer<T>(
        [NotNullWhen(true)] out IHybridCacheSerializer<T>? serializer
    )
    {
        if (typeof(T).IsGenericType && typeof(T).GetGenericTypeDefinition() == typeof(Result<>))
        {
            serializer =
                (IHybridCacheSerializer<T>)
                    Activator.CreateInstance(
                        typeof(SuccessSerializer<>).MakeGenericType(typeof(T).GetGenericArguments())
                    )!;
            return true;
        }
        serializer = null;
        return false;
    }

    private sealed class SuccessSerializer<TValue> : IHybridCacheSerializer<Result<TValue>>
    {
        public Result<TValue> Deserialize(ReadOnlySequence<byte> source)
        {
            var reader = new Utf8JsonReader(source);
            return JsonSerializer.Deserialize<TValue>(ref reader)!;
        }

        public void Serialize(Result<TValue> value, IBufferWriter<byte> target)
        {
            if (!value.TryGetValue(out var success, out _))
            {
                throw new InvalidOperationException("Only a successful result is cached.");
            }
            using var writer = new Utf8JsonWriter(target);
            JsonSerializer.Serialize(writer, success);
        }
    }
}
