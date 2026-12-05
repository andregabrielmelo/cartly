namespace Cartly.UseCases;

/// <summary>
/// Names the request field a validation failure belongs to. What reports a failure doesn't know
/// which input it came from: value objects such as <c>Money</c> and <c>Quantity</c>, and
/// <see cref="Interfaces.IIdentityService"/>'s <see cref="Authentication.AccountErrors"/>. The use
/// case, which knows its command, does.
/// </summary>
public static class ResultFields
{
    /// <summary>The same result, with <paramref name="field"/> on validation errors that name none.</summary>
    public static Result<T> ForField<T>(this Result<T> result, string field) =>
        result.ForField(field, errorCode: null);

    /// <inheritdoc cref="ForField{T}(Result{T}, string)"/>
    public static Result ForField(this Result result, string field) =>
        result.ForField(field, errorCode: null);

    /// <summary>
    /// The same result, with <paramref name="field"/> on the validation errors that name none
    /// and carry <paramref name="errorCode"/> (any code when it's <c>null</c>).
    /// </summary>
    public static Result<T> ForField<T>(this Result<T> result, string field, string? errorCode)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Status == ResultStatus.Invalid
            ? Result<T>.Invalid(WithField(result.ValidationErrors, field, errorCode))
            : result;
    }

    /// <inheritdoc cref="ForField{T}(Result{T}, string, string?)"/>
    public static Result ForField(this Result result, string field, string? errorCode)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Status == ResultStatus.Invalid
            ? Result.Invalid(WithField(result.ValidationErrors, field, errorCode))
            : result;
    }

    private static List<ValidationError> WithField(
        IEnumerable<ValidationError> errors,
        string field,
        string? errorCode
    ) =>
        [
            .. errors.Select(error =>
                string.IsNullOrEmpty(error.Identifier)
                && (errorCode is null || error.ErrorCode == errorCode)
                    ? new ValidationError(
                        field,
                        error.ErrorMessage,
                        error.ErrorCode,
                        error.Severity
                    )
                    : error
            ),
        ];
}
