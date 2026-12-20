using Ardalis.Specification;
using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.InvitationAggregate.Events;
using Cartly.Core.Aggregates.InvitationAggregate.Handlers;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Interfaces;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.InvitationAggregate;

public class InvitationCreatedEventHandlerHandle
{
    private readonly IRepository<User> _users = Substitute.For<IRepository<User>>();
    private readonly IRepository<ShoppingList> _lists = Substitute.For<IRepository<ShoppingList>>();
    private readonly IEmailSender _emails = Substitute.For<IEmailSender>();
    private readonly ShoppingList _list = New();

    public InvitationCreatedEventHandlerHandle()
    {
        _users.GetByIdAsync(Owner, Arg.Any<CancellationToken>()).Returns(TestUsers.Saved(1));
        _lists
            .FirstOrDefaultAsync(
                Arg.Any<ShoppingListByInvitationIdSpecification>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(_list);
    }

    private async Task Handle(EmailAddress? inviteeEmail) =>
        await new InvitationCreatedEventHandler(_users, _lists, _emails).Handle(
            new InvitationCreatedEvent(InvitationId.New(), Owner, inviteeEmail, "t0ken", Now),
            TestContext.Current.CancellationToken
        );

    private Task SentNothing() =>
        _emails
            .DidNotReceiveWithAnyArgs()
            .SendAsync<InvitationEmail>(default!, TestContext.Current.CancellationToken);

    [Fact]
    public async Task EmailsTheInviteeWithTheInviterTheListAndTheToken()
    {
        await Handle(EmailAddress.Create("bea@example.com"));

        await _emails
            .Received(1)
            .SendAsync(
                new InvitationEmail(
                    "bea@example.com",
                    TestUsers.Name.Value,
                    _list.Name.Value,
                    "t0ken",
                    Now
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task SendsNothingForALinkInvitation()
    {
        await Handle(null);

        await SentNothing();
    }

    [Fact]
    public async Task SendsNothingWhenTheListIsGone()
    {
        _lists
            .FirstOrDefaultAsync(
                Arg.Any<ISingleResultSpecification<ShoppingList>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(default(ShoppingList));

        await Handle(EmailAddress.Create("bea@example.com"));

        await SentNothing();
    }
}
