namespace Cartly.SharedKernel.Results;

/// <summary>
/// What kind of failure an <see cref="Error"/> is, which decides its HTTP status in Web's
/// <c>ResultExtensions.ToProblem</c>. That switch has no discard arm and CS8509 is an error, so a
/// new member doesn't build until it has a status.
/// </summary>
public enum ErrorType
{
    /// <summary>400: input the domain refuses, past the request validator.</summary>
    Validation,

    /// <summary>401: no signed-in caller where one is needed.</summary>
    Unauthorized,

    /// <summary>403: the caller may see the resource but not do this.</summary>
    Forbidden,

    /// <summary>404: no such resource, or the caller mustn't know it exists.</summary>
    NotFound,

    /// <summary>409: a business rule refuses the action.</summary>
    Conflict,

    /// <summary>412: a stale <c>If-Match</c>.</summary>
    PreconditionFailed,

    /// <summary>503: a dependency failed in a way the caller can retry. Generic detail.</summary>
    Unavailable,

    /// <summary>500: something the caller can't fix. Generic detail.</summary>
    Unexpected,
}
