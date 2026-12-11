using Cartly.UseCases.Constants;
using Cartly.UseCases.Users.ListUsers;
using Cartly.Web.ResponseShaping;

namespace Cartly.Web.Endpoints.Users.ListUsers;

public sealed class ListUsersValidator : Validator<ListUsersRequest>
{
    public ListUsersValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("page must be >= 1");

        RuleFor(x => x.PerPage)
            .InclusiveBetween(1, PaginationConstants.MaxPageSize)
            .WithMessage($"per_page must be between 1 and {PaginationConstants.MaxPageSize}");

        RuleFor(x => x.Sort)
            .Must(SortParameter.IsValid<UserSortField>)
            .WithMessage($"sort must be one of {SortParameter.Describe<UserSortField>()}");

        RuleFor(x => x.Q)
            .MaximumLength(PaginationConstants.MaxSearchLength)
            .WithMessage($"q must be at most {PaginationConstants.MaxSearchLength} characters");

        RuleFor(x => x.Fields)
            .Must(FieldsParameter.IsValid<UserRecord>)
            .WithMessage($"fields must name only {FieldsParameter.Describe<UserRecord>()}");
    }
}
