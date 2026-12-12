namespace Cartly.SharedKernel.Results;

/// <summary>
/// The outcome of an operation that returns nothing: <see cref="Success"/> or an
/// <see cref="Error"/> (a C# 15 union). Return <c>Success.Instance</c> or an error as is.
/// </summary>
public union Result(Success, Error);

/// <summary>
/// The outcome of an operation that returns a <typeparamref name="T"/>: the value or an
/// <see cref="Error"/> (a C# 15 union). Return the value or an error as is; both convert.
/// </summary>
public union Result<T>(T, Error);
