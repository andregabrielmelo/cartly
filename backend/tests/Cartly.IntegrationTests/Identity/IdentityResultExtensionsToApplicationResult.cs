using Cartly.Infrastructure.Identity;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Users;
using Microsoft.AspNetCore.Identity;

namespace Cartly.IntegrationTests.Identity;

/// <summary>
/// Identity's refusals a client can act on become semantic errors (409, or an
/// <see cref="AccountErrors"/> error); anything else is <see cref="AccountErrors.IdentityFailed"/>,
/// a generic 500. No database involved.
/// </summary>
public class IdentityResultExtensionsToApplicationResult
{
    private static readonly IdentityErrorDescriber Describer = new();

    private static Result Map(params IdentityError[] errors) =>
        IdentityResult.Failed(errors).ToApplicationResult();

    [Fact]
    public void IsSuccessForASuccess()
    {
        IdentityResult.Success.ToApplicationResult().ShouldSucceed();
    }

    [Fact]
    public void IsConflictForATakenEmail()
    {
        Map(Describer.DuplicateEmail("ada@example.com"), Describer.DuplicateUserName("ada"))
            .ShouldFailWith(UserErrors.EmailNotUnique);
    }

    [Fact]
    public void IsInvalidCodeForAWrongCode()
    {
        Map(Describer.InvalidToken()).ShouldFailWith(AccountErrors.InvalidCode);
    }

    [Fact]
    public void IsCurrentPasswordIncorrectForAWrongOne()
    {
        Map(Describer.PasswordMismatch()).ShouldFailWith(AccountErrors.CurrentPasswordIncorrect);
    }

    [Fact]
    public void IsPasswordRejectedWithEachRulesDescriptionForARefusedPassword()
    {
        var tooShort = Describer.PasswordTooShort(8);
        var noDigit = Describer.PasswordRequiresDigit();

        var result = Map(tooShort, noDigit);

        result.ShouldFailWith(
            AccountErrors.PasswordRejected([tooShort.Description, noDigit.Description])
        );
    }

    [Fact]
    public void IsIdentityFailedForAnythingElse()
    {
        Map(Describer.DefaultError(), Describer.PasswordTooShort(8))
            .ShouldFailWith(ErrorType.Unexpected)
            .Description.ShouldContain(Describer.DefaultError().Description);
        Map(Describer.InvalidUserName("a b"))
            .ShouldFailWith(ErrorType.Unexpected)
            .Description.ShouldContain(Describer.InvalidUserName("a b").Description);
    }

    [Fact]
    public void ToErrorRefusesASuccess()
    {
        Should.Throw<InvalidOperationException>(() => IdentityResult.Success.ToError());
    }
}
