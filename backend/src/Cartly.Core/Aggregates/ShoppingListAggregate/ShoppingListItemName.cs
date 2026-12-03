namespace Cartly.Core.Aggregates.ShoppingListAggregate;

[ValueObject<string>(conversions: Conversions.SystemTextJson)]
public readonly partial struct ShoppingListItemName
{
    public const int MaxLength = 100;

    private static Validation Validate(in string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Validation.Invalid("An item name cannot be empty.");
        }

        if (value.Length > MaxLength)
        {
            return Validation.Invalid(
                $"An item name cannot be longer than {MaxLength} characters."
            );
        }

        return Validation.Ok;
    }

    private static string NormalizeInput(string input) => input?.Trim() ?? string.Empty;
}
