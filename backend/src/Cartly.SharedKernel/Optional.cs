using System.Diagnostics.CodeAnalysis;

namespace Cartly.SharedKernel;

/// <summary>
/// A value that may not have been given at all, which is different from being given
/// <c>null</c>: for changes like a PATCH, where a field left out keeps its value and a field
/// given <c>null</c> removes it. <c>default</c> is unspecified. Let <typeparamref name="T"/> say
/// whether a value may be removed: <c>Optional&lt;ItemNote?&gt;</c> can be given <c>null</c>,
/// <c>Optional&lt;ItemName&gt;</c> can't.
/// </summary>
public readonly record struct Optional<T>
{
    private readonly T _value;

    public Optional(T value)
    {
        _value = value;
        IsSpecified = true;
    }

    public bool IsSpecified { get; }

    /// <summary>The value given, which may be <c>null</c> when <typeparamref name="T"/> allows it.</summary>
    /// <exception cref="InvalidOperationException">Nothing was specified.</exception>
    public T Value =>
        IsSpecified ? _value : throw new InvalidOperationException("No value was specified.");

    /// <summary>The value given, or <paramref name="current"/> when nothing was.</summary>
    public T GetValueOr(T current) => IsSpecified ? _value : current;

    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        value = _value;
        return IsSpecified;
    }

    public static implicit operator Optional<T>(T value) => new(value);

    public override string ToString() => IsSpecified ? $"{_value}" : "(unspecified)";
}
