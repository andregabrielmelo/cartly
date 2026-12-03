namespace Cartly.UnitTests.SharedKernel;

public class OptionalValue
{
    [Fact]
    public void IsUnspecifiedByDefaultAndRefusesToGiveAValue()
    {
        var nothing = default(Optional<string>);

        nothing.IsSpecified.ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => nothing.Value);
    }

    [Fact]
    public void IsSpecifiedWhenGivenAValue()
    {
        Optional<string> name = "Milk";

        name.IsSpecified.ShouldBeTrue();
        name.Value.ShouldBe("Milk");
    }

    [Fact]
    public void IsSpecifiedWhenGivenNull()
    {
        Optional<string?> removed = null;

        removed.IsSpecified.ShouldBeTrue();
        removed.Value.ShouldBeNull();
    }

    [Fact]
    public void FallsBackToTheCurrentValueOnlyWhenUnspecified()
    {
        default(Optional<string?>).GetValueOr("current").ShouldBe("current");
        new Optional<string?>(null).GetValueOr("current").ShouldBeNull();
        new Optional<string?>("new").GetValueOr("current").ShouldBe("new");
    }

    [Fact]
    public void GivesTheValueThroughTryGetValueOnlyWhenSpecified()
    {
        new Optional<int>(3).TryGetValue(out var three).ShouldBeTrue();
        three.ShouldBe(3);
        default(Optional<int>).TryGetValue(out _).ShouldBeFalse();
    }
}
