using Cartly.UseCases.Constants;
using Cartly.UseCases.Users.List;

namespace Cartly.Web.Endpoints.Users.List;

public sealed class ListUsersValidator : Validator<ListUsersRequest>
{
    public ListUsersValidator()
    {
        RuleFor(x => x.Page)
            .InclusiveBetween(1, PaginationConstants.MaxPage)
            .WithMessage($"page must be between 1 and {PaginationConstants.MaxPage}");

        RuleFor(x => x.PerPage)
            .InclusiveBetween(1, PaginationConstants.MaxPageSize)
            .WithMessage($"per_page must be between 1 and {PaginationConstants.MaxPageSize}");

        RuleFor(x => x.Sort)
            .Must(SortParameter.IsValid<UserSortField>)
            .WithMessage($"sort must be one of {SortParameter.Describe<UserSortField>()}");

        RuleFor(x => x.Q)
            .MaximumLength(PaginationConstants.MaxSearchLength)
            .WithMessage($"q must be at most {PaginationConstants.MaxSearchLength} characters");
    }
}
