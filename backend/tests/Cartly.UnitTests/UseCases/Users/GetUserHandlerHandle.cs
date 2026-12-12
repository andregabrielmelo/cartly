using Cartly.Core.Aggregates.UserAggregate.Specifications;
using Cartly.UseCases.Users.Get;

namespace Cartly.UnitTests.UseCases.Users;

// Spike: inside the namespace, so it wins over the global Ardalis.Result using.
using Cartly.Core.Errors;
using Cartly.SharedKernel.Results;

public class GetUserHandlerHandle
{
    private readonly IRepository<User> _repository = Substitute.For<IRepository<User>>();

    private Task<Result<Cartly.UseCases.Users.UserDto>> Get() =>
        new GetUserHandler(_repository)
            .Handle(new GetUserQuery(UserId.From(1)), TestContext.Current.CancellationToken)
            .AsTask();

    private void RepositoryReturns(User? user) =>
        _repository
            .FirstOrDefaultAsync(Arg.Any<UserByIdSpecification>(), Arg.Any<CancellationToken>())
            .Returns(user);

    [Fact]
    public async Task ReturnsTheUserWithTheirPhoneNumber()
    {
        var user = TestUsers.Saved();
        user.UpdatePhoneNumber(new PhoneNumber("+44", "5551234", "7"));
        RepositoryReturns(user);

        var result = await Get();

        var found = result.Value.ShouldBeOfType<Cartly.UseCases.Users.UserDto>();
        found.Name.ShouldBe(TestUsers.Name);
        found.PhoneNumber!.ToString().ShouldBe("+44 5551234 x7");
    }

    [Fact]
    public async Task ReturnsNoPhoneNumberForAUserWithout()
    {
        RepositoryReturns(TestUsers.Saved());

        var result = await Get();

        result.Value.ShouldBeOfType<Cartly.UseCases.Users.UserDto>().PhoneNumber.ShouldBeNull();
    }

    [Fact]
    public async Task ReturnsNotFoundGivenAnUnknownId()
    {
        RepositoryReturns(null);

        (await Get()).Value.ShouldBeOfType<Error>().Code.ShouldBe(ErrorCodes.UserNotFound);
    }
}
