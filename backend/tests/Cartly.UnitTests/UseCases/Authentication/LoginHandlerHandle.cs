using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authentication.Login;
using Cartly.UseCases.Interfaces;

namespace Cartly.UnitTests.UseCases.Authentication;

public class LoginHandlerHandle
{
    private readonly IIdentityService _identity = Substitute.For<IIdentityService>();

    private void PasswordCheckReturns(Result<AccountDto> result) =>
        _identity
            .CheckPasswordAsync(TestUsers.Email, "a-password", Arg.Any<CancellationToken>())
            .Returns(result);

    private Task<Result> Login() =>
        new LoginHandler(_identity)
            .Handle(
                new LoginCommand(TestUsers.Email.Address, "a-password"),
                TestContext.Current.CancellationToken
            )
            .AsTask();

    [Fact]
    public async Task SignsInGivenTheRightPassword()
    {
        PasswordCheckReturns(TestUsers.Account(id: 7));

        var result = await Login();

        result.ShouldSucceed();
        await _identity.Received(1).SignInAsync(UserId.From(7), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReturnsUnauthorizedWithoutSigningInWhenTheCredentialsAreRefused()
    {
        PasswordCheckReturns(AccountErrors.WrongCredentials);

        (await Login()).ShouldFailWith(ErrorType.Unauthorized);
        await _identity
            .DidNotReceiveWithAnyArgs()
            .SignInAsync(UserId.From(1), CancellationToken.None);
    }

    [Fact]
    public async Task PassesOnForbiddenForAnUnconfirmedEmail()
    {
        PasswordCheckReturns(AccountErrors.EmailNotConfirmed);

        var result = await Login();

        result.ShouldFailWith(AccountErrors.EmailNotConfirmed);
        await _identity
            .DidNotReceiveWithAnyArgs()
            .SignInAsync(UserId.From(1), CancellationToken.None);
    }
}
