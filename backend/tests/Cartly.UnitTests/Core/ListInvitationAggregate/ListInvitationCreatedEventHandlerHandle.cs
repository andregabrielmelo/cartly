using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Events;
using Cartly.Core.Aggregates.ListInvitationAggregate.Handlers;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Interfaces;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ListInvitationAggregate;

public class ListInvitationCreatedEventHandlerHandle
{
    private readonly IRepository<User> _users = Substitute.For<IRepository<User>>();
    private readonly IRepository<ShoppingList> _lists = Substitute.For<IRepository<ShoppingList>>();
    private readonly IEmailSender _emails = Substitute.For<IEmailSender>();
    private readonly ShoppingList _list = New();

    public ListInvitationCreatedEventHandlerHandle()
    {
        _users.GetByIdAsync(Owner, Arg.Any<CancellationToken>()).Returns(TestUsers.Saved(1));
        _lists.GetByIdAsync(_list.Id, Arg.Any<CancellationToken>()).Returns(_list);
    }

    private async Task Handle(EmailAddress? inviteeEmail) =>
        await new ListInvitationCreatedEventHandler(_users, _lists, _emails).Handle(
            new ListInvitationCreatedEvent(
                ListInvitationId.New(),
                _list.Id,
                Owner,
                inviteeEmail,
                "t0ken",
                Now
            ),
            TestContext.Current.CancellationToken
        );

    private Task SentNothing() =>
        _emails
            .DidNotReceiveWithAnyArgs()
            .SendAsync<InvitationEmail>(default!, TestContext.Current.CancellationToken);

    [Fact]
    public async Task EmailsTheInviteeWithTheInviterTheListAndTheToken()
    {
        await Handle(EmailAddress.From("bea@example.com"));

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
        _lists.GetByIdAsync(_list.Id, Arg.Any<CancellationToken>()).Returns((ShoppingList?)null);

        await Handle(EmailAddress.From("bea@example.com"));

        await SentNothing();
    }
}
