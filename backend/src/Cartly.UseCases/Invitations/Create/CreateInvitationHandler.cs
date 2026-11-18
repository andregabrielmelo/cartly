using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;
using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Interfaces;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.Invitations.Create;

/// <summary>
/// Saves the invitation, then emails an email invitation's link. Sending is the use case's own
/// reaction, after the save: a failed send is logged (never with the token) and reported as
/// <c>EmailSent = false</c>, and the owner still gets the link to share another way.
/// </summary>
public class CreateInvitationHandler(
    ShoppingListAccess access,
    IRepository<ListInvitation> invitations,
    IRepository<User> users,
    ICurrentUser currentUser,
    IInvitationEmailSender emailSender,
    ILoggerAdapter<CreateInvitationHandler> logger,
    TimeProvider time
) : ICommandHandler<CreateInvitationCommand, Result<CreatedInvitationDto>>
{
    public async ValueTask<Result<CreatedInvitationDto>> Handle(
        CreateInvitationCommand command,
        CancellationToken cancellationToken
    )
    {
        var loaded = await access.LoadAsync(
            command.ListId,
            ShoppingListAction.Manage,
            cancellationToken,
            readOnly: true
        );
        if (!loaded.IsSuccess)
        {
            return loaded.Failed<CreatedInvitationDto>();
        }
        var list = loaded.Value;
        var now = time.GetUtcNow();
        var open = await invitations.CountAsync(
            new OpenInvitationsForListSpecification(list.Id, now),
            cancellationToken
        );
        if (open >= ListInvitation.MaxOpenPerList)
        {
            return Result<CreatedInvitationDto>.Conflict(ListInvitationErrors.TooManyOpen);
        }

        var created = ListInvitation.Create(
            list.Id,
            currentUser.Id!.Value,
            command.Role,
            command.InviteeEmail,
            command.ExpiresInDays is { } days ? TimeSpan.FromDays(days) : null,
            command.MaxUses,
            now
        );
        if (!created.IsSuccess)
        {
            return created.Failed<CreatedInvitationDto>();
        }
        var (invitation, token) = created.Value;
        await invitations.AddAsync(invitation, cancellationToken);

        var emailSent = false;
        if (command.InviteeEmail is { } email)
        {
            var inviter = await users.GetByIdAsync(currentUser.Id!.Value, cancellationToken);
            try
            {
                await emailSender.SendAsync(
                    email.Value,
                    inviter?.Name.Value ?? "Someone",
                    list.Name.Value,
                    invitation.Role.ToString(),
                    token,
                    invitation.ExpiresAtUtc,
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
