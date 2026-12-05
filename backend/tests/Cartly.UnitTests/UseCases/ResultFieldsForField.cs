using Cartly.UseCases;

namespace Cartly.UnitTests.UseCases;

public class ResultFieldsForField
{
    [Fact]
    public void NamesTheFieldOnErrorsThatHaveNone()
    {
        var result = Result<int>
            .Invalid(new ValidationError { ErrorMessage = "Too many decimals." })
            .ForField("priceAmount");

        var error = result.ValidationErrors.ShouldHaveSingleItem();
        error.Identifier.ShouldBe("priceAmount");
        error.ErrorMessage.ShouldBe("Too many decimals.");
    }

    [Fact]
    public void KeepsAFieldAnErrorAlreadyNames()
    {
        var result = Result
            .Invalid(new ValidationError("budget", "Must be positive."))
            .ForField("x");

        result.ValidationErrors.ShouldHaveSingleItem().Identifier.ShouldBe("budget");
    }

    [Fact]
    public void LeavesOtherResultsAlone()
    {
        Result<int>.Success(3).ForField("x").Value.ShouldBe(3);
        Result.Conflict("Not active.").ForField("x").Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void NamesOnlyTheErrorsWithTheGivenCode()
    {
        var result = Result
            .Invalid(
                new ValidationError { ErrorCode = "A", ErrorMessage = "First." },
                new ValidationError { ErrorCode = "B", ErrorMessage = "Second." }
            )
            .ForField("first", "A")
            .ForField("second", "B");

        result
            .ValidationErrors.Select(error => (error.Identifier, error.ErrorCode))
            .ShouldBe([("first", "A"), ("second", "B")]);
    }

    [Fact]
    public void KeepsAFieldAnErrorWithTheCodeAlreadyNames()
    {
        var result = Result
            .Invalid(new ValidationError("password", "Too short.", "A", ValidationSeverity.Error))
            .ForField("newPassword", "A");

        result.ValidationErrors.ShouldHaveSingleItem().Identifier.ShouldBe("password");
    }
}
