using Ardalis.GuardClauses;

namespace Cartly.Core.ValueObjects;

/// <summary>
/// An amount in a currency. Never negative, and never with more decimals than the currency has:
/// too many is rejected, not rounded. Adding amounts in different currencies is a programming
/// error, so it throws.
/// </summary>
public sealed class Money : ValueObject
{
    private Money(decimal amount, Currency currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public Currency Currency { get; }

    public static Money Zero(Currency currency) => new(0m, Guard.Against.Null(currency));

    /// <summary>
    /// An amount from the outside world: invalid when negative or too precise. The failure names
    /// no field; the caller knows which input the amount came from.
    /// </summary>
    public static Result<Money> Create(decimal amount, Currency currency)
    {
        Guard.Against.Null(currency);
        if (amount < 0)
        {
            return Invalid("An amount can't be negative.");
        }
        if (!currency.Fits(amount))
        {
            return Invalid(
                $"An amount in {currency.Code} can't have more than {currency.MinorUnits} decimal places."
            );
        }
        return new Money(amount, currency);
    }

    /// <summary>An amount computed from valid amounts, rounded to the currency as receipts are.</summary>
    public static Money Rounded(decimal amount, Currency currency) =>
        new(Guard.Against.Negative(currency.Round(amount)), currency);

    public Money Add(Money other)
    {
        Guard.Against.Null(other);
        if (other.Currency != Currency)
        {
            throw new InvalidOperationException(
                $"Can't add {other.Currency.Code} to {Currency.Code}."
            );
        }
        return new Money(Amount + other.Amount, Currency);
    }

    public override string ToString() =>
        $"{Currency.Code} {Amount.ToString("F" + Currency.MinorUnits, System.Globalization.CultureInfo.InvariantCulture)}";

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }

    private static Result<Money> Invalid(string message) =>
        Result<Money>.Invalid(new ValidationError { ErrorMessage = message });
}
