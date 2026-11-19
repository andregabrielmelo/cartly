using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Invitations.Create;
using Cartly.Web.Configurations;
using Cartly.Web.Endpoints.ShoppingLists;
using Cartly.Web.Extensions;

namespace Cartly.Web.Endpoints.Invitations;

public sealed class CreateInvitationRequest
{
    public Guid Id { get; set; }

    /// <summary>Editor or Viewer.</summary>
    public required string Role { get; set; }

    /// <summary>Invite this address (single use, emailed to it); leave it out for a link.</summary>
    public string? Email { get; set; }

    /// <summary>1–30 days; 7 by default.</summary>
    public int? ExpiresInDays { get; set; }

    /// <summary>For a link: how many people may use it, 1–20 (default 1).</summary>
    public int? MaxUses { get; set; }
}

public class CreateEndpoint(IMediator mediator)
    : Endpoint<
        CreateInvitationRequest,
        Results<Created<CreatedInvitationResponse>, ProblemHttpResult>
    >
{
    public override void Configure()
    {
        Post("/lists/{id}/invitations");
        Options(x => x.RequireRateLimiting(RateLimitingConfigurations.InvitationsPolicy));

        Summary(s =>
        {
            s.Summary = "Invite someone to a list";
            s.Description =
                "Creates an invitation by email (single use, only for that confirmed address, and "
                + "emailed to it) or a link for up to maxUses people. The token is returned only "
                + "now; share it as /invite#t={token}. Owner only.";
            s.ExampleRequest = new CreateInvitationRequest
            {
                Role = "Editor",
                Email = "bea@example.com",
            };
            s.Responses[201] = "The invitation and its token";
            s.Responses[400] = "Invalid request data";
            s.Responses[403] = "You aren't the owner";
            s.Responses[404] = "No such list, or not yours";
            s.Responses[409] = "Too many open invitations";
            s.Responses[429] = "Too many invitations; try again later";
        });

        Tags("Invitations");

        Description(builder =>
            builder
                .Accepts<CreateInvitationRequest>()
                .Produces<CreatedInvitationResponse>(201, "application/json")
                .ProducesProblem(400)
                .ProducesProblem(403)
                .ProducesProblem(404)
                .ProducesProblem(409)
                .ProducesProblem(429)
        );
    }

    public override async Task<
        Results<Created<CreatedInvitationResponse>, ProblemHttpResult>
    > ExecuteAsync(CreateInvitationRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(
            new CreateInvitationCommand(
                ShoppingListId.From(request.Id),
                ShoppingListRules.ParseEnum<ShoppingListRole>(request.Role)!.Value,
                string.IsNullOrWhiteSpace(request.Email) ? null : new EmailAddress(request.Email),
                request.ExpiresInDays,
                request.MaxUses
            ),
            cancellationToken
        );
        return result.ToCreatedResult(
            created => $"/lists/{request.Id}/invitations/{created.Invitation.Id.Value}",
            created => new CreatedInvitationResponse(
                InvitationRecord.From(created.Invitation),
                created.Token,
                created.EmailSent
            )
        );
    }
}

public sealed class CreateInvitationValidator : Validator<CreateInvitationRequest>
{
    public CreateInvitationValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Role)
            .NotEmpty()
            .Must(role =>
                string.Equals(role, "Editor", StringComparison.OrdinalIgnoreCase)
                || string.Equals(role, "Viewer", StringComparison.OrdinalIgnoreCase)
            )
            .WithMessage("Must be Editor or Viewer.");
        RuleFor(x => x.Email)
            .EmailAddress()
            .MaximumLength(320)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.ExpiresInDays).InclusiveBetween(1, 30);
        RuleFor(x => x.MaxUses).InclusiveBetween(1, 20);
    }
}
