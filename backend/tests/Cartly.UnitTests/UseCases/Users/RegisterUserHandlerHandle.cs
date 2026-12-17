using Cartly.Core.Aggregates.UserAggregate.Events;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Caching;
using Cartly.UseCases.Interfaces;
using Cartly.UseCases.Users;
using Cartly.UseCases.Users.Register;
using Mediator;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;

namespace Cartly.UnitTests.UseCases.Users;

public class RegisterUserHandlerHandle
{
    private readonly IIdentityService _identity = Substitute.For<IIdentityService>();
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly HybridCache _cache = Substitute.For<HybridCache>();

    private static readonly RegisterUserCommand Command = new(
        TestUsers.Name,
        TestUsers.Email.Address,
        "secret-password"
    );

    public RegisterUserHandlerHandle() => RoleAdditionReturns(Result.Success);

    private void RoleAdditionReturns(Result result) =>
        _identity
            .AddToRolesAsync(UserId.From(1), [], CancellationToken.None)
            .ReturnsForAnyArgs(result);

    private void CreationReturns(Result<UserId> result) =>
        _identity
            .CreateUserAsync(
                TestUsers.Name,
                TestUsers.Email,
                "secret-password",
                Arg.Any<CancellationToken>()
            )
            .Returns(result);

    private Task<Result<UserId>> Register(RegisterUserCommand? command = null) =>
        new RegisterUserHandler(
            _identity,
            _mediator,
            _cache,
            NullLogger<RegisterUserHandler>.Instance
        )
            .Handle(command ?? Command, TestContext.Current.CancellationToken)
            .AsTask();

    [Fact]
    public async Task ReturnsTheNewUsersId()
    {
        CreationReturns(UserId.From(5));

        var result = await Register();

        result.ShouldSucceed().ShouldBe(UserId.From(5));
    }

    [Fact]
    public async Task CreatesNoAccountGivenAnInvalidEmail()
    {
        var result = await Register(Command with { Email = "ada@localhost" });

        result.ShouldFailWith(AccountErrors.InvalidEmail);
        await _identity
            .DidNotReceiveWithAnyArgs()
            .CreateUserAsync(
                TestUsers.Name,
                default!,
                default!,
                TestContext.Current.CancellationToken
            );
    }

    [Fact]
    public async Task SucceedsAndAnnouncesTheUserWhenTheConfirmationEmailFails()
    {
        CreationReturns(UserId.From(5));
        _identity
            .SendEmailConfirmationAsync(UserId.From(5), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("SMTP down"));

        var result = await Register();

        result.ShouldSucceed();
        await _mediator
            .Received(1)
            .Publish(Arg.Any<UserRegisteredDomainEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PublishesUserRegisteredWithTheIdNameAndEmail()
    {
        CreationReturns(UserId.From(5));

        await Register();

        await _mediator
            .Received(1)
            .Publish(
                Arg.Is<UserRegisteredDomainEvent>(raised =>
                    raised.UserId == UserId.From(5)
                    && raised.Name == TestUsers.Name
                    && raised.Email == TestUsers.Email
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task EmailsTheConfirmationLinkBeforeAnnouncingTheRegistration()
    {
        CreationReturns(UserId.From(5));

        await Register();

        Received.InOrder(() =>
        {
            _ = _identity.SendEmailConfirmationAsync(UserId.From(5), Arg.Any<CancellationToken>());
            _ = _mediator
                .Publish(Arg.Any<UserRegisteredDomainEvent>(), Arg.Any<CancellationToken>())
                .AsTask();
        });
    }

    [Fact]
    public async Task AddsTheNewAccountToMember()
    {
        CreationReturns(UserId.From(5));

        await Register();

        await _identity
            .Received(1)
            .AddToRolesAsync(
                UserId.From(5),
                Arg.Is<IEnumerable<Role>>(roles => roles.SequenceEqual(new[] { Role.Member })),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task PassesOnAFailedRoleAdditionAndSendsAndPublishesNothing()
    {
        CreationReturns(UserId.From(5));
        RoleAdditionReturns(AccountErrors.IdentityFailed(["Role refused."]));

        var result = await Register();

        result.ShouldFailWith(ErrorType.Unexpected);
        await _identity
            .DidNotReceiveWithAnyArgs()
            .SendEmailConfirmationAsync(UserId.From(1), CancellationToken.None);
        await _mediator
            .DidNotReceive()
            .Publish(Arg.Any<UserRegisteredDomainEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PassesOnARefusedPassword()
    {
        var rejected = AccountErrors.PasswordRejected(["Too short."]);
        CreationReturns(rejected);

        var result = await Register();

        result.ShouldFailWith(rejected);
    }

    [Fact]
    public async Task PassesOnAConflictAndSendsAndPublishesNothing()
    {
        CreationReturns(UserErrors.EmailNotUnique);

        var result = await Register();

        result.ShouldFailWith(ErrorType.Conflict);
        await _identity
            .DidNotReceiveWithAnyArgs()
            .AddToRolesAsync(UserId.From(1), [], CancellationToken.None);
        await _identity
            .DidNotReceiveWithAnyArgs()
            .SendEmailConfirmationAsync(UserId.From(1), CancellationToken.None);
        await _mediator
            .DidNotReceive()
            .Publish(Arg.Any<UserRegisteredDomainEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DropsTheCachedUserListAfterPublishing()
    {
        CreationReturns(UserId.From(5));

        await Register();

        Received.InOrder(() =>
        {
            _ = _mediator
                .Publish(Arg.Any<UserRegisteredDomainEvent>(), Arg.Any<CancellationToken>())
                .AsTask();
            _ = _cache.RemoveByTagAsync(CacheTags.UserList, Arg.Any<CancellationToken>()).AsTask();
        });
    }

    [Fact]
    public async Task LeavesTheCacheAloneWhenRegistrationFails()
    {
        CreationReturns(UserErrors.EmailNotUnique);

        await Register();

        _cache.ReceivedCalls().ShouldBeEmpty();
    }
}
