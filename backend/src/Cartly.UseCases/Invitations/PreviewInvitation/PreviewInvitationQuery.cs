namespace Cartly.UseCases.Invitations.PreviewInvitation;

/// <summary>
/// What an invitation is for, so its holder can decide: the list's name, who invited them and the
/// role. Any token that can't be used is the same <c>NotFound</c>. Not cached.
/// </summary>
public record PreviewInvitationQuery(string Token) : IQuery<Result<InvitationPreviewDto>>;
