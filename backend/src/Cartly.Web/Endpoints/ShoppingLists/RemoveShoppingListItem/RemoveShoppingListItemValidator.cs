namespace Cartly.Web.Endpoints.ShoppingLists.RemoveShoppingListItem;

public sealed class RemoveShoppingListItemValidator : Validator<RemoveShoppingListItemRequest>
{
    public RemoveShoppingListItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
    }
}
