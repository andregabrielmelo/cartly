using System.Buffers.Text;
using System.Text;
using Ardalis.Specification;
using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ListInvitationAggregate.Events;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Interfaces;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.Invitations;
using Cartly.UseCases.Invitations.Create;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.UseCases.Invitations;

public class CreateInvitationHandlerHandle
{
    private readonly IRepository<ShoppingList> _lists = Substitute.For<IRepository<ShoppingList>>();
    private readonly IRepository<ListInvitation> _invitations = Substitute.For<
        IRepository<ListInvitation>
    >();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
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
        _tokenHasher.Hash(Arg.Any<string>()).Returns(call => HashOf(call.Arg<string>()));
    }

    // Stands in for the keyed hash: any function of the token tells which token was hashed.
    private static byte[] HashOf(string token) => Encoding.UTF8.GetBytes(token);

    private Task<Result<CreatedInvitationDto>> Create(string? email) =>
        new CreateInvitationHandler(
            _lists,
            _invitations,
            _currentUser,
            _tokenHasher,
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
                Arg.Is<ListInvitation>(invitation =>
                    invitation.TokenHash.SequenceEqual(HashOf(token))
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task InvitesTheEmailWithTheTokenItReturns()
    {
        var token = (await Create("bea@example.com")).ShouldSucceed().Token;

        await _invitations
            .Received(1)
            .AddAsync(
                Arg.Is<ListInvitation>(invitation =>
                    invitation.InviteeEmail == EmailAddress.From("bea@example.com")
                    && invitation.DomainEvents.OfType<ListInvitationCreatedEvent>().Single().Token
                        == token
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task RefusesAnInvalidEmail()
    {
        var created = await Create("bea@localhost");

        created.ShouldFailWith(AccountErrors.InvalidEmail);
    }
}
