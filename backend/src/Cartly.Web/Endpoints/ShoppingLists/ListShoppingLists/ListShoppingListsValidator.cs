using Cartly.UseCases.Constants;

namespace Cartly.Web.Endpoints.ShoppingLists.ListShoppingLists;

public sealed class ListShoppingListsValidator : Validator<ListShoppingListsRequest>
{
    public ListShoppingListsValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("page must be >= 1");
        RuleFor(x => x.PerPage)
            .InclusiveBetween(1, PaginationConstants.MaxPageSize)
            .WithMessage($"per_page must be between 1 and {PaginationConstants.MaxPageSize}");
    }
}
