using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Interfaces;

namespace Cartly.Infrastructure.Email.Templates.EmailConfirmation;

/// <summary>
/// The email that confirms a new account's address, which doubles as the welcome.
/// <paramref name="Code"/> is Identity's confirmation code, Base64Url-encoded: never log it.
/// </summary>
public sealed record EmailConfirmationEmail(string To, UserId UserId, string Code) : IEmail;
