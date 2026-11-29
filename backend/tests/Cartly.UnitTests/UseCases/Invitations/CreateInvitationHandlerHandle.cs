using Ardalis.Specification;
using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Interfaces;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.Invitations;
using Cartly.UseCases.Invitations.Create;
using Cartly.UseCases.ShoppingLists;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.UseCases.Invitations;

public class CreateInvitationHandlerHandle
{
    private readonly IRepository<ShoppingList> _lists = Substitute.For<IRepository<ShoppingList>>();
    private readonly IRepository<ListInvitation> _invitations = Substitute.For<
        IRepository<ListInvitation>
    >();
    private readonly IRepository<User> _users = Substitute.For<IRepository<User>>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IEmailNotificationService _emails =
        Substitute.For<IEmailNotificationService>();
    private readonly ShoppingList _list = New();

    public CreateInvitationHandlerHandle()
    {
        _currentUser.Id.Returns(Owner);
        _lists
            .FirstOrDefaultAsync(
                Arg.Any<ISingleResultSpecification<ShoppingList>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_list);
        _users.GetByIdAsync(Owner, Arg.Any<CancellationToken>()).Returns(TestUsers.Saved(1));
    }

    private Task<Result<CreatedInvitationDto>> Create(EmailAddress? email) =>
        new CreateInvitationHandler(
            new ShoppingListAccess(_lists, _currentUser),
            _invitations,
            _users,
            _currentUser,
            _emails,
            Substitute.For<ILoggerAdapter<CreateInvitationHandler>>(),
            TimeProvider.System
        )
            .Handle(
                new CreateInvitationCommand(_list.Id, email, null, null),
                TestContext.Current.CancellationToken
            )
            .AsTask();

    [Fact]
    public async Task AsksForTheInvitationEmailWithTheListAndTheToken()
    {
        var created = await Create(new EmailAddress("bea@example.com"));

        created.IsSuccess.ShouldBeTrue();
        created.Value.EmailSent.ShouldBeTrue();
        await _emails
            .Received(1)
            .SendInvitationAsync(
                Arg.Is<InvitationEmailModel>(model =>
                    model.To == "bea@example.com"
                    && model.InviterName == TestUsers.Name.Value
                    && model.ListName == _list.Name.Value
                    && model.Token == created.Value.Token
                    && model.ExpiresAtUtc == created.Value.Invitation.ExpiresAtUtc
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task SendsNoEmailForALinkInvitation()
    {
        var created = await Create(null);

        created.IsSuccess.ShouldBeTrue();
        created.Value.EmailSent.ShouldBeFalse();
        await _emails
            .DidNotReceiveWithAnyArgs()
            .SendInvitationAsync(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ReportsAFailedSendWithoutFailingTheInvitation()
    {
        _emails
            .SendInvitationAsync(Arg.Any<InvitationEmailModel>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("SMTP is down")));

        var created = await Create(new EmailAddress("bea@example.com"));

        created.IsSuccess.ShouldBeTrue();
        created.Value.EmailSent.ShouldBeFalse();
    }
}
