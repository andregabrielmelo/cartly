using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authentication.ConfirmEmail;
using Cartly.UseCases.Authentication.ForgotPassword;
using Cartly.UseCases.Authentication.ResendConfirmation;
using Cartly.UseCases.Authentication.ResetPassword;
using Cartly.UseCases.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;

namespace Cartly.UnitTests.UseCases.Authentication;

/// <summary>The thin handlers over <see cref="IIdentityService"/>'s email and code flows.</summary>
public class AccountEmailHandlersHandle
{
    private readonly IIdentityService _identity = Substitute.For<IIdentityService>();
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ConfirmEmailPassesOnAnInvalidCode()
    {
        _identity
            .ConfirmEmailAsync(UserId.From(3), "code", Arg.Any<CancellationToken>())
            .Returns(AccountErrors.InvalidCode);

        var result = await new ConfirmEmailHandler(_identity).Handle(
            new ConfirmEmailCommand(UserId.From(3), "code"),
            Cancellation
        );

        result.ShouldFailWith(AccountErrors.InvalidCode);
    }

    [Fact]
    public async Task ResendConfirmationAlwaysSucceeds()
    {
        var result = await new ResendConfirmationHandler(
            _identity,
            NullLogger<ResendConfirmationHandler>.Instance
        ).Handle(new ResendConfirmationCommand(TestUsers.Email.Address), Cancellation);

        result.ShouldSucceed();
        await _identity
            .Received(1)
            .SendEmailConfirmationAsync(TestUsers.Email, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ForgotPasswordAlwaysSucceeds()
    {
        var result = await new ForgotPasswordHandler(
            _identity,
            NullLogger<ForgotPasswordHandler>.Instance
        ).Handle(new ForgotPasswordCommand(TestUsers.Email.Address), Cancellation);

        result.ShouldSucceed();
        await _identity
            .Received(1)
            .SendPasswordResetAsync(TestUsers.Email, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResendConfirmationSucceedsWhenTheEmailCannotBeSent()
    {
        _identity
            .SendEmailConfirmationAsync(TestUsers.Email, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("SMTP down"));

        var result = await new ResendConfirmationHandler(
            _identity,
            NullLogger<ResendConfirmationHandler>.Instance
        ).Handle(new ResendConfirmationCommand(TestUsers.Email.Address), Cancellation);

        result.ShouldSucceed();
    }

    [Fact]
    public async Task ForgotPasswordSucceedsWhenTheEmailCannotBeSent()
    {
        _identity
            .SendPasswordResetAsync(TestUsers.Email, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("SMTP down"));

        var result = await new ForgotPasswordHandler(
            _identity,
            NullLogger<ForgotPasswordHandler>.Instance
        ).Handle(new ForgotPasswordCommand(TestUsers.Email.Address), Cancellation);

        result.ShouldSucceed();
    }

    [Fact]
    public async Task ResetPasswordPassesOnTheIdentityResult()
    {
        _identity
            .ResetPasswordAsync(
                TestUsers.Email,
                "code",
                "new-password",
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success);

        var result = await new ResetPasswordHandler(_identity).Handle(
            new ResetPasswordCommand(TestUsers.Email.Address, "code", "new-password"),
            Cancellation
        );

        result.ShouldSucceed();
    }

    [Fact]
    public async Task ResetPasswordPassesOnARefusal()
    {
        var rejected = AccountErrors.PasswordRejected(["Too common."]);
        _identity
            .ResetPasswordAsync(
                TestUsers.Email,
                "code",
                "new-password",
                Arg.Any<CancellationToken>()
            )
            .Returns(rejected);

        var result = await new ResetPasswordHandler(_identity).Handle(
            new ResetPasswordCommand(TestUsers.Email.Address, "code", "new-password"),
            Cancellation
        );

        result.ShouldFailWith(rejected);
    }
}
