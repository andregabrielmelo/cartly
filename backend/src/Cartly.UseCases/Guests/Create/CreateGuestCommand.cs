namespace Cartly.UseCases.Guests.Create;

/// <summary>
/// Makes a throwaway guest account with sample lists and signs it in, so someone can try Cartly
/// without registering (ADR 048). Anonymous and rate limited.
/// </summary>
public record CreateGuestCommand : ICommand<Result<UserId>>;
