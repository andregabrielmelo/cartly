using System.Buffers.Text;
using System.Security.Cryptography;
using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.UseCases.ShoppingLists;
using Microsoft.Extensions.Logging;

namespace Cartly.UseCases.Invitations.CreateInvitation;

/// <summary>
/// Saves the invitation, then emails an email invitation's link. Sending is the use case's own
/// reaction, after the save: a failed send is logged (never with the token) and reported as
/// <c>EmailSent = false</c>, and the owner still gets the link to share another way.
/// </summary>
public class CreateInvitationHandler(
    IRepository<ShoppingList> shoppingLists,
    IRepository<ListInvitation> listInvitations,
    IRepository<User> users,
    ICurrentUser currentUser,
    IEmailNotificationService emailNotifications,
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
            return Result<CreatedInvitationDto>.Unauthorized();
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
            return Result<CreatedInvitationDto>.Forbidden(
                "Only the list's owner can invite people."
            );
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

        // Only the hash is stored; the token exists once, in this response (and the email).
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));
        var tokenHash = tokenHasher.Hash(token);
        var created = ListInvitation.Create(
            tokenHash,
            list.Id,
            userId.Value,
            command.InviteeEmail,
            command.ExpiresInDays is not null
                ? TimeSpan.FromDays(command.ExpiresInDays.Value)
                : null,
            command.MaxUses,
            now
        );
        if (!created.IsSuccess)
        {
            return created.Map();
        }

        var invitation = created.Value;
        await listInvitations.AddAsync(invitation, cancellationToken);

        var emailSent = false;
        if (command.InviteeEmail is not null)
        {
            var email = command.InviteeEmail;
            var inviter = await users.GetByIdAsync(userId.Value, cancellationToken);
            if (inviter is null)
            {
                return Result<CreatedInvitationDto>.NotFound("Inviter not found.");
            }

            try
            {
                await emailNotifications.SendInvitationAsync(
                    new InvitationEmailModel(
                        email.Value,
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
