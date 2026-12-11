using Cartly.UseCases.ShoppingLists.GetShoppingList;
using Cartly.Web.ResponseShaping;

namespace Cartly.Web.Endpoints.ShoppingLists.GetShoppingList;

public sealed class GetShoppingListValidator : Validator<GetShoppingListRequest>
{
    public GetShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Fields)
            .Must(FieldsParameter.IsValid<ShoppingListRecord>)
            .WithMessage($"fields must name only {FieldsParameter.Describe<ShoppingListRecord>()}");
        RuleFor(x => x.Expand)
            .Must(ExpandParameter.IsValid<ShoppingListExpansions>)
            .WithMessage(
                $"expand must name only {ExpandParameter.Describe<ShoppingListExpansions>()}"
            );
    }
}
