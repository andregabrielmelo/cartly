using Ardalis.Result;
using Cartly.Infrastructure.Identity;
using Cartly.UseCases.Authentication;
using Microsoft.AspNetCore.Identity;

namespace Cartly.IntegrationTests.Identity;

/// <summary>
/// Identity's refusals a client can act on become semantic results (409, or an
/// <see cref="AccountErrors"/> code with no field: the use case names it); anything else stays a
/// generic error. No database involved.
/// </summary>
public class IdentityResultExtensionsToApplicationResult
{
    private static readonly IdentityErrorDescriber Describer = new();

    private static Result Map(params IdentityError[] errors) =>
        IdentityResult.Failed(errors).ToApplicationResult();

    [Fact]
    public void IsSuccessForASuccess()
    {
        IdentityResult.Success.ToApplicationResult().IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void IsConflictForATakenEmail()
    {
        Map(Describer.DuplicateEmail("ada@example.com"), Describer.DuplicateUserName("ada"))
            .Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void IsInvalidCodeForAWrongCode()
    {
        ShouldBeOnlyCode(Map(Describer.InvalidToken()), AccountErrors.InvalidCode);
    }

    [Fact]
    public void IsCurrentPasswordIncorrectForAWrongOne()
    {
        ShouldBeOnlyCode(Map(Describer.PasswordMismatch()), AccountErrors.CurrentPasswordIncorrect);
    }

    [Fact]
    public void IsPasswordRejectedWithEachRulesDescriptionForARefusedPassword()
    {
        var tooShort = Describer.PasswordTooShort(8);
        var noDigit = Describer.PasswordRequiresDigit();

        var result = Map(tooShort, noDigit);

        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ValidationErrors.ShouldAllBe(error =>
            error.ErrorCode == AccountErrors.PasswordRejected
            && string.IsNullOrEmpty(error.Identifier)
        );
        result
            .ValidationErrors.Select(error => error.ErrorMessage)
            .ShouldBe([tooShort.Description, noDigit.Description]);
    }

    [Fact]
    public void StaysAnErrorForAnythingElse()
    {
        Map(Describer.DefaultError(), Describer.PasswordTooShort(8))
            .Status.ShouldBe(ResultStatus.Error);
        Map(Describer.InvalidUserName("a b")).Status.ShouldBe(ResultStatus.Error);
    }

    private static void ShouldBeOnlyCode(Result result, string code)
    {
        result.Status.ShouldBe(ResultStatus.Invalid);
        var error = result.ValidationErrors.ShouldHaveSingleItem();
        error.ErrorCode.ShouldBe(code);
        error.Identifier.ShouldBeNullOrEmpty();
    }
}
