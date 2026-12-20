using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authentication.CreateToken;
using Cartly.UseCases.Interfaces;

namespace Cartly.UnitTests.UseCases.Authentication;

public class CreateTokenHandlerHandle
{
    private readonly IIdentityService _identity = Substitute.For<IIdentityService>();
    private readonly ITokenClaimsService _tokens = Substitute.For<ITokenClaimsService>();

    private void PasswordCheckReturns(Result<AccountDto> result) =>
        _identity
            .CheckPasswordAsync(TestUsers.Email, "a-password", Arg.Any<CancellationToken>())
            .Returns(result);

    private Task<Result<AccessToken>> CreateToken() =>
        new CreateTokenHandler(_identity, _tokens)
            .Handle(
                new CreateTokenCommand(TestUsers.Email.Address, "a-password"),
                TestContext.Current.CancellationToken
            )
            .AsTask();

    [Fact]
    public async Task IssuesATokenGivenTheRightPassword()
    {
        PasswordCheckReturns(TestUsers.Account(id: 7));
        var token = new AccessToken("a.signed.token", DateTimeOffset.UnixEpoch);
        _tokens.GetTokenAsync(UserId.From(7), Arg.Any<CancellationToken>()).Returns(token);

        var result = await CreateToken();

        result.ShouldSucceed().ShouldBe(token);
        await _identity.DidNotReceiveWithAnyArgs().SignInAsync(UserId.From(1), default);
    }

    [Fact]
    public async Task ReturnsUnauthorizedWithoutATokenWhenTheCredentialsAreRefused()
    {
        PasswordCheckReturns(AccountErrors.WrongCredentials);

        (await CreateToken()).ShouldFailWith(ErrorType.Unauthorized);
        await _tokens.DidNotReceiveWithAnyArgs().GetTokenAsync(UserId.From(1), default);
    }

    [Fact]
    public async Task PassesOnForbiddenForAnUnconfirmedEmail()
    {
        PasswordCheckReturns(AccountErrors.EmailNotConfirmed);

        var result = await CreateToken();

        result.ShouldFailWith(AccountErrors.EmailNotConfirmed);
        await _tokens.DidNotReceiveWithAnyArgs().GetTokenAsync(UserId.From(1), default);
    }
}
