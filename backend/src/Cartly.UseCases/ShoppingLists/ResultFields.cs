namespace Cartly.UseCases.ShoppingLists;

/// <summary>
/// Names the request field a domain validation failure belongs to. Value objects such as
/// <c>Money</c> and <c>Quantity</c> report a failure without a field, since they don't know which
/// input they came from; the use case does.
/// </summary>
public static class ResultFields
{
    /// <summary>The same result, with <paramref name="field"/> on validation errors that name none.</summary>
    public static Result<T> ForField<T>(this Result<T> result, string field)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Status == ResultStatus.Invalid
            ? Result<T>.Invalid(WithField(result.ValidationErrors, field))
            : result;
    }

    /// <inheritdoc cref="ForField{T}(Result{T}, string)"/>
    public static Result ForField(this Result result, string field)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Status == ResultStatus.Invalid
            ? Result.Invalid(WithField(result.ValidationErrors, field))
            : result;
    }

    private static List<ValidationError> WithField(
        IEnumerable<ValidationError> errors,
        string field
    ) =>
        [
            .. errors.Select(error =>
                string.IsNullOrEmpty(error.Identifier)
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
