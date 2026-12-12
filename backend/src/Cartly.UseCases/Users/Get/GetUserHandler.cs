using Cartly.Core.Aggregates.UserAggregate.Specifications;

namespace Cartly.UseCases.Users.Get;

// Spike: inside the namespace, so it wins over the global Ardalis.Result using.
using Cartly.SharedKernel.Results;

public class GetUserHandler(IRepository<User> repository)
    : IQueryHandler<GetUserQuery, Result<UserDto>>
{
    public async ValueTask<Result<UserDto>> Handle(
        GetUserQuery request,
        CancellationToken cancellationToken
    )
    {
        var user = await repository.FirstOrDefaultAsync(
            new UserByIdSpecification(request.UserId),
            cancellationToken
        );

        return user is null
            ? UserErrors.NotFoundError
            : new UserDto(user.Id, user.Name, user.PhoneNumber);
    }
}
