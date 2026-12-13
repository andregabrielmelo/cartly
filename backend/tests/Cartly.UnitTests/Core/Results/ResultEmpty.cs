using System.Globalization;

namespace Cartly.UnitTests.Core.Results;

/// <summary>
/// A <c>default</c> result holds no case. Every member refuses it, so it can't pass for a
/// failure and travel on as one.
/// </summary>
public class ResultEmpty
{
    [Fact]
    public void RefusesToSayWhetherAnEmptyResultSucceeded()
    {
        Should.Throw<InvalidOperationException>(() => default(Result).IsSuccess);
        Should.Throw<InvalidOperationException>(() => default(Result<int>).IsSuccess);
    }

    [Fact]
    public void RefusesToGiveTheErrorOfAnEmptyResult()
    {
        Should.Throw<InvalidOperationException>(() => default(Result).Error);
        Should.Throw<InvalidOperationException>(() => default(Result<int>).Error);
    }

    [Fact]
    public void RefusesToGiveTheValueOfAnEmptyResult()
    {
        Should.Throw<InvalidOperationException>(() => default(Result<int>).GetValue());
    }

    [Fact]
    public void StopsAHandlerPassingAnEmptyResultOn()
    {
        static Result<string> PassOn(Result<int> result)
        {
            if (!result.IsSuccess)
            {
                return result.Error;
            }
            return result.GetValue().ToString(CultureInfo.InvariantCulture);
        }

        Should.Throw<InvalidOperationException>(() => PassOn(default));
    }

    [Fact]
    public void AnswersForAValueAndAnError()
    {
        Result<int> value = 3;
        Result<int> error = Result.NotFound("Not found.");

        value.IsSuccess.ShouldBeTrue();
        value.Error.ShouldBeNull();
        value.GetValue().ShouldBe(3);
        error.IsSuccess.ShouldBeFalse();
        error.Error.Description.ShouldBe("Not found.");
        Should.Throw<InvalidOperationException>(() => error.GetValue());
        Result.Success.IsSuccess.ShouldBeTrue();
        Result.Success.Error.ShouldBeNull();
    }
}
