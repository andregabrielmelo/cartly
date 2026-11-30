using Ardalis.GuardClauses;
using Cartly.Core.Enumerations;

namespace Cartly.Core.ValueObjects;

/// <summary>
/// An amount in a currency. Never negative, and never with more decimals than the currency has
/// (its ISO 4217 minor units, <see cref="Currency.MinorUnits"/>): an amount from outside that has
/// too many is rejected, not rounded. Amounts this computes (<see cref="Times"/>,
/// <see cref="PerUnit"/>) are rounded as receipts are: to the currency's minor units, halves away
/// from zero. Adding amounts in different currencies is a programming error, so it throws.
/// </summary>
/// <remarks>
/// A <see cref="Money"/> is always exact to its currency's minor units (Fowler's Money). An
/// amount that needs fractions of a minor unit, such as a unit price more precise than the
/// currency or an exchange rate, gets a type of its own, never a looser <see cref="Money"/>: the
/// two behave differently under arithmetic. Splitting a sum between several people needs an
/// allocation that keeps every cent (Fowler's <c>allocate</c>), not a multiplication; see the
/// backlog's cost-splitting entry.
/// </remarks>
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
            return Result<Money>.Invalid(
                new ValidationError { ErrorMessage = "An amount can't be negative." }
            );
        }
        if (!currency.Fits(amount))
        {
            return Result<Money>.Invalid(
                new ValidationError
                {
                    ErrorMessage =
                        $"An amount in {currency.Code} can't have more than {currency.MinorUnits} decimal places.",
                }
            );
        }
        return new Money(amount, currency);
    }

    /// <summary>An amount computed from valid amounts, rounded to the currency as receipts are.</summary>
    public static Money Rounded(decimal amount, Currency currency) =>
        new(Guard.Against.Negative(currency.Round(amount)), currency);

    /// <summary>
    /// This amount times <paramref name="factor"/>, rounded to the currency: a unit price times a
    /// quantity is a line total (2.083 kg at 5.99 is 12.48).
    /// </summary>
    public Money Times(decimal factor) => Rounded(Amount * factor, Currency);

    /// <summary>
    /// The price of one unit when <paramref name="quantity"/> units cost <paramref name="total"/>,
    /// rounded to the currency (10.00 for 3 is 3.33, whose line total is then 9.99).
    /// </summary>
    public static Money PerUnit(decimal total, decimal quantity, Currency currency)
    {
        Guard.Against.NegativeOrZero(quantity);
        return Rounded(total / quantity, Guard.Against.Null(currency));
    }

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
}
