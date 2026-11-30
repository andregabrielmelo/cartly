namespace Cartly.Web.Endpoints.ShoppingLists.Items.Remove;

public sealed class RemoveShoppingListItemValidator : Validator<RemoveShoppingListItemRequest>
{
    public RemoveShoppingListItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
    }
}
