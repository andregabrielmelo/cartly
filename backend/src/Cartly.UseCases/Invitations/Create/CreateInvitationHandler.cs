using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Errors;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Email.Templates;
using Cartly.Core.Interfaces;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.Settings;
using Cartly.UseCases.ShoppingLists;
using Microsoft.Extensions.Options;

namespace Cartly.UseCases.Invitations.Create;

/// <summary>
/// Saves the invitation, then emails an email invitation's link. Sending is the use case's own
/// reaction, after the save: a failed send is logged (never with the token) and reported as
/// <c>EmailSent = false</c>, and the owner still gets the link to share another way.
/// </summary>
public class CreateInvitationHandler(
    ShoppingListAccess shoppingListAccess,
    IRepository<ListInvitation> listInvitations,
    IRepository<User> users,
    ICurrentUser currentUser,
    IEmailSender emailSender,
    IOptions<WebAppSettings> webApp,
    IOptions<EmailSettings> emailSettings,
    ILoggerAdapter<CreateInvitationHandler> logger,
    TimeProvider time
) : ICommandHandler<CreateInvitationCommand, Result<CreatedInvitationDto>>
{
    public async ValueTask<Result<CreatedInvitationDto>> Handle(
        CreateInvitationCommand command,
        CancellationToken cancellationToken
    )
    {
        if (currentUser.Id is null)
        {
            return Result<CreatedInvitationDto>.Unauthorized();
        }

        var loaded = await shoppingListAccess.LoadAsync(
            command.ListId,
            ShoppingListAction.Manage,
            cancellationToken,
            readOnly: true
        );
        if (!loaded.IsSuccess)
        {
            return loaded.Map();
        }

        var list = loaded.Value;
        var now = time.GetUtcNow();
        var openInvitationsCount = await listInvitations.CountAsync(
            new OpenInvitationsForListSpecification(list.Id, now),
            cancellationToken
        );
        if (openInvitationsCount >= ListInvitation.MaxOpenPerList)
        {
            return ListInvitationErrors.TooManyOpen;
        }

        var (token, tokenHash) = InvitationTokens.New();
        var created = ListInvitation.Create(
            tokenHash,
            list.Id,
            currentUser.Id.Value,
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
            var inviter = await users.GetByIdAsync(currentUser.Id.Value, cancellationToken);
            if (inviter is null)
            {
                return Result<CreatedInvitationDto>.NotFound("Inviter not found.");
            }

            try
            {
                // The token goes in the link's fragment, which browsers never send to a server.
                var link = webApp.Value.Link($"/invite#t={Uri.EscapeDataString(token)}");
                var inviterName = inviter.Name.Value ?? "Someone";
                await emailSender.SendAsync(
                    email.Value,
                    emailSettings.Value.FromAddress,
                    InvitationEmail.Subject(inviterName, list.Name.Value),
                    InvitationEmail.Body(
                        inviterName,
                        list.Name.Value,
                        link,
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
