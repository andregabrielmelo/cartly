using System.Buffers.Text;
using System.Text;
using Ardalis.Specification;
using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Interfaces;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.Invitations;
using Cartly.UseCases.Invitations.Create;
using Microsoft.Extensions.Logging.Abstractions;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.UseCases.Invitations;

public class CreateInvitationHandlerHandle
{
    private readonly IRepository<ShoppingList> _lists = Substitute.For<IRepository<ShoppingList>>();
    private readonly IRepository<Invitation> _invitations = Substitute.For<
        IRepository<Invitation>
    >();
    private readonly IRepository<User> _users = Substitute.For<IRepository<User>>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IEmailSender _emails = Substitute.For<IEmailSender>();
    private readonly ITokenHasher _tokenHasher = Substitute.For<ITokenHasher>();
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
        _tokenHasher.Hash(Arg.Any<string>()).Returns(call => HashOf(call.Arg<string>()));
    }

    // Stands in for the keyed hash: any function of the token tells which token was hashed.
    private static byte[] HashOf(string token) => Encoding.UTF8.GetBytes(token);

    private Task<Result<CreatedInvitationDto>> Create(string? email) =>
        new CreateInvitationHandler(
            _lists,
            _invitations,
            _users,
            _currentUser,
            _emails,
            _tokenHasher,
            NullLogger<CreateInvitationHandler>.Instance,
            TimeProvider.System
        )
            .Handle(
                new CreateInvitationCommand(_list.Id, email, null, null),
                TestContext.Current.CancellationToken
            )
            .AsTask();

    [Fact]
    public async Task ReturnsARandomBase64UrlTokenOfTokenBytes()
    {
        var created = await Create(null);

        var token = created.ShouldSucceed().Token;
        Base64Url.DecodeFromChars(token).Length.ShouldBe(CreateInvitationHandler.TokenBytes);
        (await Create(null)).ShouldSucceed().Token.ShouldNotBe(token);
    }

    [Fact]
    public async Task StoresOnlyTheTokensHash()
    {
        var token = (await Create(null)).ShouldSucceed().Token;

        await _invitations
            .Received(1)
            .AddAsync(
                Arg.Is<Invitation>(invitation => invitation.TokenHash.SequenceEqual(HashOf(token))),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LinksTheInvitationToTheList()
    {
        var created = (await Create(null)).ShouldSucceed();

        _list.HasInvitation(created.Invitation.Id).ShouldBeTrue();
    }

    [Fact]
    public async Task RefusesMoreThanTheMaximumOfOpenInvitations()
    {
        _invitations
            .CountAsync(Arg.Any<ISpecification<Invitation>>(), Arg.Any<CancellationToken>())
            .Returns(ShoppingList.MaxOpenInvitations);

        (await Create(null)).ShouldFailWith(ErrorType.Conflict);

        _list.Invitations.ShouldBeEmpty();
    }

    [Fact]
    public async Task AsksForTheInvitationEmailWithTheListAndTheToken()
    {
        var created = await Create("bea@example.com");

        created.ShouldSucceed().EmailSent.ShouldBeTrue();
        await _emails
            .Received(1)
            .SendAsync(
                Arg.Is<InvitationEmail>(email =>
                    email.To == "bea@example.com"
                    && email.InviterName == TestUsers.Name.Value
                    && email.ListName == _list.Name.Value
                    && email.Token == created.ShouldSucceed().Token
                    && email.ExpiresAtUtc == created.ShouldSucceed().Invitation.ExpiresAtUtc
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RefusesAnInvalidEmail()
    {
        var created = await Create("bea@localhost");

        created.ShouldFailWith(ErrorType.Invalid);
    }

    [Fact]
    public async Task SendsNoEmailForALinkInvitation()
    {
        var created = await Create(null);

        created.ShouldSucceed().EmailSent.ShouldBeFalse();
        await _emails
            .DidNotReceiveWithAnyArgs()
            .SendAsync<InvitationEmail>(default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ReportsAFailedSendWithoutFailingTheInvitation()
    {
        _emails
            .SendAsync(Arg.Any<InvitationEmail>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("SMTP is down")));

        var created = await Create("bea@example.com");

        created.ShouldSucceed().EmailSent.ShouldBeFalse();
    }
}
