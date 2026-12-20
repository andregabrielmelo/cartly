using Cartly.Core.Interfaces;

namespace Cartly.Infrastructure.Email.Templates.PasswordReset;

/// <summary>
/// The email with a link to choose a new password. <paramref name="Code"/> is Identity's reset
/// code, Base64Url-encoded: never log it.
/// </summary>
public sealed record PasswordResetEmail(string To, string Code) : IEmail;
