using Cartly.UseCases.Constants;
using Cartly.UseCases.ShoppingLists.ListShoppingLists;
using Cartly.Web.ResponseShaping;

namespace Cartly.Web.Endpoints.ShoppingLists.ListShoppingLists;

public sealed class ListShoppingListsValidator : Validator<ListShoppingListsRequest>
{
    public ListShoppingListsValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("page must be >= 1");
        RuleFor(x => x.PerPage)
            .InclusiveBetween(1, PaginationConstants.MaxPageSize)
            .WithMessage($"per_page must be between 1 and {PaginationConstants.MaxPageSize}");
        RuleFor(x => x.Sort)
            .Must(SortParameter.IsValid<ShoppingListSortField>)
            .WithMessage($"sort must be one of {SortParameter.Describe<ShoppingListSortField>()}");
        RuleFor(x => x.Q)
            .MaximumLength(PaginationConstants.MaxSearchLength)
            .WithMessage($"q must be at most {PaginationConstants.MaxSearchLength} characters");
        RuleFor(x => x.Fields)
            .Must(FieldsParameter.IsValid<ShoppingListSummaryRecord>)
            .WithMessage(
                $"fields must name only {FieldsParameter.Describe<ShoppingListSummaryRecord>()}"
            );
    }
}
