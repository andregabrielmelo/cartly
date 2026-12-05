namespace Cartly.Web.Endpoints.Invitations.PreviewInvitation;

/// <summary>What an invitation is for. <c>listId</c> is where to join: <c>POST /shopping-lists/{listId}/members</c>.</summary>
public sealed record InvitationPreviewResponse(
    Guid ListId,
    string ListName,
    string? InvitedBy,
    bool ForEmail
);
