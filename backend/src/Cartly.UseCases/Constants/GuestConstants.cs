namespace Cartly.UseCases.Constants;

/// <summary>The limits of "Try it as a guest" (ADR 048).</summary>
public static class GuestConstants
{
    /// <summary>
    /// How long a guest account lives. <c>DeleteExpiredGuestsCommand</c> then deletes it, and its
    /// lists with it.
    /// </summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    /// <summary>
    /// The most guest accounts that may exist at once; each visitor makes two (the guest and the
    /// friend their sample lists are shared with). It bounds what a flood of guests can store and
    /// what one cleanup deletes.
    /// </summary>
    public const int MaxAccounts = 1000;

    /// <summary>The domain of guests' made-up email addresses, reserved by RFC 2606: nothing is ever delivered there.</summary>
    public const string EmailDomain = "guest.invalid";
}
