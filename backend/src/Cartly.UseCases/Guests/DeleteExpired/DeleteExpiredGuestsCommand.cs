namespace Cartly.UseCases.Guests.DeleteExpired;

/// <summary>
/// Deletes the guest accounts older than <see cref="Constants.GuestConstants.Lifetime"/>, and with
/// them their lists, memberships and invitations. Sent every hour by Infrastructure's
/// <c>DeleteExpiredGuestsJob</c>; answers how many it deleted.
/// </summary>
public record DeleteExpiredGuestsCommand : ICommand<Result<int>>;
