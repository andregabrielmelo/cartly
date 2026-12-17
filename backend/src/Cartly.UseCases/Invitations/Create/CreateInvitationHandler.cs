using System.Buffers.Text;
using System.Security.Cryptography;
using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.InvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Interfaces;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.ShoppingLists;
using Microsoft.Extensions.Logging;

namespace Cartly.UseCases.Invitations.Create;

/// <summary>
/// Saves the invitation and the list's link to it together, then emails an email invitation's
/// link. Sending is the use case's own reaction, after the save: a failed send is logged (never
/// with the token) and reported as <c>EmailSent = false</c>, and the owner still gets the link to
/// share another way.
/// </summary>
public class CreateInvitationHandler(
    IRepository<ShoppingList> shoppingLists,
    IRepository<Invitation> invitations,
    IRepository<User> users,
    ICurrentUser currentUser,
    IEmailSender emailSender,
    ITokenHasher tokenHasher,
    ILogger<CreateInvitationHandler> logger,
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

        // Only the hash is stored; the token exists once, in this response (and the email).
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        var tokenHash = tokenHasher.Hash(token);
        // A lifetime or a number of uses out of range throws (the request validator refuses it first).
        var invitation = Invitation.Create(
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

        var emailSent = false;
        if (inviteeEmail is not null)
        {
            var inviter = await users.GetByIdAsync(userId.Value, cancellationToken);
            if (inviter is null)
            {
                return InvitationErrors.InviterNotFound;
            }

            try
            {
                await emailSender.SendAsync(
                    new InvitationEmail(
                        inviteeEmail.Address,
                        inviter.Name.Value ?? "Someone",
                        list.Name.Value,
                        token,
                        invitation.ExpiresAtUtc
                    ),
                    cancellationToken
                );
                emailSent = true;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(
                    "Could not email invitation {InvitationId} for list {ListId}: {Error}",
                    invitation.Id.Value,
                    list.Id.Value,
                    exception.Message
                );
            }
        }
        return new CreatedInvitationDto(InvitationDto.From(invitation), token, emailSent);
    }
}
