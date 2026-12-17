using System.Buffers.Text;
using System.Security.Cryptography;
using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.Invitations.Create;

/// <summary>
/// Saves the invitation and returns its token, for the owner to share. Emailing an email
/// invitation's link is a reaction to it, in Core's <c>ListInvitationCreatedEventHandler</c>
/// (ADR 046).
/// </summary>
public class CreateInvitationHandler(
    IRepository<ShoppingList> shoppingLists,
    IRepository<ListInvitation> listInvitations,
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
            new ShoppingListByIdSpecification(command.ListId),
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

        EmailAddress? inviteeEmail = null;
        if (command.InviteeEmail is not null)
        {
            var email = EmailAddress.Create(command.InviteeEmail);
            if (!email.IsSuccess)
            {
                return email.Error;
            }
            inviteeEmail = email.GetValue();
        }

        var now = time.GetUtcNow();
        var openInvitationsCount = await listInvitations.CountAsync(
            new OpenInvitationsForListSpecification(list.Id, now),
            cancellationToken
        );
        if (openInvitationsCount >= ListInvitation.MaxOpenPerList)
        {
            return ListInvitationErrors.TooManyOpen;
        }

        // Only the hash is stored; the token exists once, in this response and the event that emails it.
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        var tokenHash = tokenHasher.Hash(token);
        // A lifetime or a number of uses out of range throws (the request validator refuses it first).
        var invitation = ListInvitation.Create(
            token,
            tokenHash,
            list.Id,
            userId.Value,
            inviteeEmail,
            command.ExpiresInDays is not null
                ? TimeSpan.FromDays(command.ExpiresInDays.Value)
                : null,
            command.MaxUses,
            now
        );

        await listInvitations.AddAsync(invitation, cancellationToken);

        return new CreatedInvitationDto(InvitationDto.From(invitation), token);
    }
}
