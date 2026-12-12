namespace Cartly.Core.Errors;

/// <summary>
/// Every <see cref="SharedKernel.Results.Error"/>'s code, in one place. Constants, so an endpoint
/// can match one in a switch arm (<c>Error { Code: ErrorCodes.ShoppingListNotFound }</c>).
/// </summary>
public static class ErrorCodes
{
    public const string NotSignedIn = "Authentication.NotSignedIn";

    public const string ShoppingListNotFound = "ShoppingList.NotFound";
    public const string ShoppingListItemNeedsQuantity = "ShoppingList.ItemNeedsQuantity";

    public const string UserNotFound = "User.NotFound";

    /// <summary>Spike only: an Ardalis.Result failure bridged into an <c>Error</c>.</summary>
    public const string Bridged = "Bridged";
}
