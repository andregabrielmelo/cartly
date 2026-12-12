using Cartly.Core.Interfaces;

namespace Cartly.UseCases.Invitations.CreateInvitation;

/// <summary>
/// The email that invites someone to a shopping list. It carries the token rather than a link:
/// Infrastructure builds the link, with the token in its fragment so it never reaches a server log
/// (ADR 021).
/// </summary>
public sealed record InvitationEmail(
    string To,
    string InviterName,
    string ListName,
    string Token,
    DateTimeOffset ExpiresAtUtc
) : IEmail;
