using System.Diagnostics.CodeAnalysis;
using Ardalis.GuardClauses;
using Cartly.Core.Enumerations;

namespace Cartly.Core.ValueObjects;

/// <summary>
/// An amount in a currency, never with more decimals than the currency has (its ISO 4217 minor
/// units, <see cref="Currency.MinorUnits"/>). A given amount (<see cref="Create"/>,
/// <see cref="TryCreate"/>) is never negative, and one with too many decimals is rejected, not rounded. Arithmetic may go
/// below zero (<see cref="Subtract"/>, <see cref="Negate"/>): a difference, such as how far a
/// total is over a budget, can be negative. Amounts this computes (<see cref="Times"/>,
/// <see cref="PerUnit"/>) are rounded as receipts are: to the currency's minor units, halves away
/// from zero. Adding, subtracting or comparing amounts in different currencies is a programming
/// error, so it throws; converting one is an <see cref="ExchangeRate"/>'s job.
/// </summary>
/// <remarks>
/// A <see cref="Money"/> is always exact to its currency's minor units (Fowler's Money). An
/// amount that needs fractions of a minor unit, such as a unit price more precise than the
/// currency or an exchange rate, gets a type of its own, never a looser <see cref="Money"/>: the
/// two behave differently under arithmetic. Splitting a sum between several people is
/// <see cref="Allocate"/>, which keeps every cent, never a multiplication.
/// </remarks>
public sealed class Money : ValueObject, IComparable<Money>
{
    // Every amount comes through here, computed and stored ones too, so it only has the rules all
    // of them follow. A difference may be negative; Create refuses a negative given amount.
    private Money(decimal amount, Currency currency)
    {
        Guard.Against.Null(currency);
        if (!currency.Fits(amount))
        {
            throw new ArgumentException(
                $"An amount in {currency.Code} can't have more than {currency.MinorUnits} decimal places.",
                nameof(amount)
            );
        }

        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public Currency Currency { get; }

    public bool IsZero => Amount == 0m;

    public bool IsNegative => Amount < 0m;

    public static Money Zero(Currency currency) => new(0m, currency);

    /// <summary>
    /// An amount the code knows is valid. Input nothing has checked goes through
    /// <see cref="TryCreate"/> (ADR 045).
    /// </summary>
    /// <exception cref="ArgumentException">The amount is negative or too precise.</exception>
    public static Money Create(decimal amount, Currency currency)
    {
        if (amount < 0)
        {
            throw new ArgumentException("An amount can't be negative.", nameof(amount));
        }
        return new Money(amount, currency);
    }

    /// <summary>An amount a user gave: false when it's negative or too precise.</summary>
    public static bool TryCreate(
        decimal amount,
        Currency currency,
        [NotNullWhen(true)] out Money? money
    )
    {
        // A missing currency is a bug, not a user's input, so it still throws.
        Guard.Against.Null(currency);

        try
        {
            money = Create(amount, currency);
            return true;
        }
        catch (ArgumentException)
        {
            money = null;
            return false;
        }
    }

    /// <summary>An amount computed from valid amounts, rounded to the currency as receipts are.</summary>
    public static Money Rounded(decimal amount, Currency currency) =>
        new(Guard.Against.Null(currency).Round(amount), currency);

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

    /// <summary>This amount minus <paramref name="other"/>, which may be negative.</summary>
    public Money Subtract(Money other)
    {
        Guard.Against.Null(other);
        if (other.Currency != Currency)
        {
            throw new InvalidOperationException(
                $"Can't subtract {other.Currency.Code} from {Currency.Code}."
            );
        }
        return new Money(Amount - other.Amount, Currency);
    }

    public Money Negate() => new(-Amount, Currency);

    /// <summary>
    /// Splits this amount by <paramref name="ratios"/> without losing a minor unit: each part gets
    /// its share rounded toward zero, and what's left is handed out one minor unit at a time to
    /// the first parts whose ratio isn't zero, so the parts always add up to this amount (0.05 by
    /// 3:7 is 0.02 and 0.03; 10.00 by 1:1:1 is 3.34, 3.33 and 3.33).
    /// </summary>
    public IReadOnlyList<Money> Allocate(params int[] ratios)
    {
        Guard.Against.NullOrEmpty(ratios);
        foreach (var ratio in ratios)
        {
            Guard.Against.Negative(ratio, nameof(ratios));
        }
        var ratioSum = Guard.Against.NegativeOrZero(
            ratios.Sum(ratio => (decimal)ratio),
            nameof(ratios)
        );

        var minorUnitsPerUnit = MinorUnitsPerUnit(Currency);
        var total = Amount * minorUnitsPerUnit;
        var parts = ratios.Select(ratio => decimal.Truncate(total * ratio / ratioSum)).ToArray();
        var remainder = total - parts.Sum();
        var step = Math.Sign(remainder);
        for (var i = 0; remainder != 0m; i++)
        {
            if (ratios[i] != 0)
            {
                parts[i] += step;
                remainder -= step;
            }
        }
        return [.. parts.Select(part => new Money(part / minorUnitsPerUnit, Currency))];
    }

    /// <summary>
    /// Orders amounts in one currency. Comparing amounts in different currencies is a programming
    /// error, so it throws; a null amount sorts first.
    /// </summary>
    public int CompareTo(Money? other)
    {
        if (other is null)
        {
            return 1;
        }
        if (other.Currency != Currency)
        {
            throw new InvalidOperationException(
                $"Can't compare {other.Currency.Code} with {Currency.Code}."
            );
        }
        return Amount.CompareTo(other.Amount);
    }

    // These hide ValueObject's operators, which compare component by component and so would
    // order amounts in different currencies instead of refusing to.
    public static bool operator <(Money left, Money right) => Compare(left, right) < 0;

    public static bool operator <=(Money left, Money right) => Compare(left, right) <= 0;

    public static bool operator >(Money left, Money right) => Compare(left, right) > 0;

    public static bool operator >=(Money left, Money right) => Compare(left, right) >= 0;

    public override string ToString() =>
        $"{Currency.Code} {Amount.ToString("F" + Currency.MinorUnits, System.Globalization.CultureInfo.InvariantCulture)}";

    // Value equality is ValueObject's (GetEqualityComponents); declared here too so tools that
    // don't read the package's source, such as CodeQL without a build, see it.
    public override bool Equals(object? obj) => base.Equals(obj);

    public override int GetHashCode() => base.GetHashCode();

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }

    private static int Compare(Money? left, Money? right) =>
        left is null ? (right is null ? 0 : -1) : left.CompareTo(right);

    private static decimal MinorUnitsPerUnit(Currency currency)
    {
        var factor = 1m;
        for (var i = 0; i < currency.MinorUnits; i++)
        {
            factor *= 10m;
        }
        return factor;
    }
}
