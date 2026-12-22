namespace Cartly.UseCases.Guests;

public static class GuestErrors
{
    /// <summary>
    /// <see cref="Constants.GuestConstants.MaxAccounts"/> guests already exist. Unavailable (a
    /// 503 with a generic detail): it passes once the cleanup deletes the oldest.
    /// </summary>
    public static readonly Error TooManyGuests = Result.Unavailable(
        "Too many guest accounts exist; try again once the cleanup deletes the oldest."
    );
}
