namespace Cartly.Core.Exceptions;

/// <summary>
/// A save broke a unique constraint, such as a second user with the same email. Thrown by the
/// repository instead of the database provider's exception, so use cases can turn the
/// constraints they expect into a <c>Conflict</c> result without depending on EF Core.
/// </summary>
public sealed class UniqueConstraintViolationException(string constraintName, Exception inner)
    : Exception($"The unique constraint '{constraintName}' was violated.", inner)
{
    /// <summary>The database constraint or index name, such as <c>ix_users_email</c>.</summary>
    public string ConstraintName { get; } = constraintName;
}
