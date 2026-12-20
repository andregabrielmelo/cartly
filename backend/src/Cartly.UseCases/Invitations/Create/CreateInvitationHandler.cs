using System.Buffers.Text;
using System.Security.Cryptography;
using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.InvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.Invitations.Create;

/// <summary>
/// Saves the invitation and the list's link to it together, and returns its token, for the owner
/// to share. Emailing an email invitation's link is a reaction to it, in Core's
/// <c>InvitationCreatedEventHandler</c> (ADR 046).
/// </summary>
public class CreateInvitationHandler(
    IRepository<ShoppingList> shoppingLists,
    IRepository<Invitation> invitations,
    ICurrentUser currentUser,
    ITokenHasher tokenHasher,
    TimeProvider time
) : ICommandHandler<CreateInvitationCommand, Result<CreatedInvitationDto>>
{
    /// <summary>256 random bits, written as base64url so the token fits a link's fragment.</summary>
    public const int TokenBytes = 32;

    public async ValueTask<Result<CreatedInvitationDto>> Handle(
        CreateInvitationCommand command,
        CancellationToken cancellationToken
    )
    {
        var userId = currentUser.Id;
        if (userId is null)
        {
            return AuthenticationErrors.NotSignedIn;
        }
        var list = await shoppingLists.FirstOrDefaultAsync(
            new ShoppingListWithInvitationsSpecification(command.ListId),
            cancellationToken
        );
        // Someone not on the list never learns it exists.
        if (list is null || list.RoleOf(userId) is null)
        {
            return ShoppingListErrors.NotFound;
        }
        if (!list.IsOwnedBy(userId))
        {
            return ShoppingListErrors.OwnerOnlyInvite;
        }
        // An email invitation makes Cartly email any address the caller types; a guest, who
        // anyone can become in one click, may only make links (ADR 048).
        if (
            command.InviteeEmail is not null
            && !currentUser.HasPermission(Permission.InvitationsEmail)
        )
        {
            return ShoppingListErrors.EmailInviteNotAllowed;
        }

        EmailAddress? inviteeEmail = null;
        if (
            command.InviteeEmail is not null
            && !EmailAddress.TryCreate(command.InviteeEmail, out inviteeEmail)
        )
        {
            return AccountErrors.InvalidEmail;
        }

        var now = time.GetUtcNow();
        var openInvitationsCount = await invitations.CountAsync(
            new OpenInvitationsByIdsSpecification(
                [.. list.Invitations.Select(link => link.InvitationId)],
                now
            ),
            cancellationToken
        );
        if (openInvitationsCount >= ShoppingList.MaxOpenInvitations)
        {
            return ShoppingListErrors.TooManyOpenInvitations;
        }

        // Only the hash is stored; the token exists once, in this response and the event that emails it.
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        var tokenHash = tokenHasher.Hash(token);
        // A lifetime or a number of uses out of range throws (the request validator refuses it first).
        var invitation = Invitation.Create(
            token,
            tokenHash,
            userId.Value,
            inviteeEmail,
            command.ExpiresInDays is not null
                ? TimeSpan.FromDays(command.ExpiresInDays.Value)
                : null,
            command.MaxUses,
            now
        );

        // Both are tracked by the request's one unit of work, so this saves them together. The list's
        // version makes two invitations racing for its last place conflict (409).
        list.AddInvitation(invitation.Id);
        await invitations.AddAsync(invitation, cancellationToken);

        return new CreatedInvitationDto(InvitationDto.From(invitation), token);
    }
}
