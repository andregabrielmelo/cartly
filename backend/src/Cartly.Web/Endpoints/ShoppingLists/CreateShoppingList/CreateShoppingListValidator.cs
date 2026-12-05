using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.Web.Endpoints.ShoppingLists.CreateShoppingList;

public sealed class CreateShoppingListValidator : Validator<CreateShoppingListRequest>
{
    public CreateShoppingListValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .Must(text => text is null || !string.IsNullOrWhiteSpace(text))
            .WithMessage("Must not be blank.")
            .MaximumLength(ShoppingListName.MaxLength);
        RuleFor(x => x.Store).MaximumLength(StoreName.MaxLength);
        RuleFor(x => x.Currency)
            .NotEmpty()
            .Must(code =>
                Currency.TryFromName(code?.Trim() ?? string.Empty, ignoreCase: true, out _)
            )
            .WithMessage(
                $"Must be one of: {string.Join(", ", Currency.List.Select(currency => currency.Name))}."
            );
    }
}
