namespace Cartly.Core.Errors;

/// <summary>
/// Every <see cref="SharedKernel.Results.Error"/>'s code, in one place: stable, unique and named
/// <c>Area.What</c>. Constants, so an endpoint can match one in a switch arm
/// (<c>Error { Code: ErrorCodes.ShoppingListNotFound }</c>) and a test can assert it.
/// </summary>
public static class ErrorCodes
{
    public const string NotSignedIn = "Authentication.NotSignedIn";

    public const string AccountWrongCredentials = "Account.WrongCredentials";
    public const string AccountEmailNotConfirmed = "Account.EmailNotConfirmed";
    public const string AccountInvalidCode = "Account.InvalidCode";
    public const string AccountCurrentPasswordIncorrect = "Account.CurrentPasswordIncorrect";
    public const string AccountPasswordRejected = "Account.PasswordRejected";
    public const string AccountIdentityFailed = "Account.IdentityFailed";

    public const string UserNotFound = "User.NotFound";
    public const string UserEmailNotUnique = "User.EmailNotUnique";
    public const string UserCannotUpdateOthers = "User.CannotUpdateOthers";
    public const string UserPhoneNumberIncomplete = "User.PhoneNumberIncomplete";

    public const string ShoppingListNotFound = "ShoppingList.NotFound";
    public const string ShoppingListItemNotFound = "ShoppingList.ItemNotFound";
    public const string ShoppingListItemNeedsQuantity = "ShoppingList.ItemNeedsQuantity";
    public const string ShoppingListOwnerOnlyUpdate = "ShoppingList.OwnerOnlyUpdate";
    public const string ShoppingListOwnerOnlyDelete = "ShoppingList.OwnerOnlyDelete";
    public const string ShoppingListOwnerOnlyRemoveMember = "ShoppingList.OwnerOnlyRemoveMember";
    public const string ShoppingListOwnerOnlyInvite = "ShoppingList.OwnerOnlyInvite";
    public const string ShoppingListOwnerOnlyListInvitations =
        "ShoppingList.OwnerOnlyListInvitations";
    public const string ShoppingListOwnerOnlyRevokeInvitation =
        "ShoppingList.OwnerOnlyRevokeInvitation";

    public const string InvitationNotUsable = "Invitation.NotUsable";
    public const string InvitationNotFound = "Invitation.NotFound";
    public const string InvitationWrongEmail = "Invitation.WrongEmail";
    public const string InvitationTooManyOpen = "Invitation.TooManyOpen";
    public const string InvitationUsedMeanwhile = "Invitation.UsedMeanwhile";
    public const string InvitationLifetimeOutOfRange = "Invitation.LifetimeOutOfRange";
    public const string InvitationUsesOutOfRange = "Invitation.UsesOutOfRange";
    public const string InvitationInviterNotFound = "Invitation.InviterNotFound";

    public const string ConcurrencyPreconditionFailed = "Concurrency.PreconditionFailed";
    public const string ConcurrencyConflict = "Concurrency.Conflict";

    /// <summary>A <c>DomainException</c> naming something not in the aggregate (404).</summary>
    public const string DomainNotFound = "Domain.NotFound";

    /// <summary>Any other <c>DomainException</c>: a business rule refused the action (409).</summary>
    public const string DomainRuleRefused = "Domain.RuleRefused";

    public const string MoneyNegative = "Money.Negative";
    public const string MoneyTooPrecise = "Money.TooPrecise";
    public const string QuantityNotPositive = "Quantity.NotPositive";
    public const string QuantityTooPrecise = "Quantity.TooPrecise";
    public const string QuantityNotWhole = "Quantity.NotWhole";
    public const string ExchangeRateSameCurrency = "ExchangeRate.SameCurrency";
    public const string ExchangeRateNotPositive = "ExchangeRate.NotPositive";
}
