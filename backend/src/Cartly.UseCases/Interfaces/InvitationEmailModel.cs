namespace Cartly.UseCases.Interfaces;

/// <summary>
/// What an invitation email says. It carries the token rather than a link: Infrastructure builds
/// the link, with the token in its fragment so it never reaches a server log (ADR 021).
/// </summary>
public sealed record InvitationEmailModel(
    string To,
    string InviterName,
    string ListName,
    string Token,
    DateTimeOffset ExpiresAtUtc
);
