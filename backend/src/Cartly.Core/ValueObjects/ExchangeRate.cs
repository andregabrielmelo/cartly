using Ardalis.GuardClauses;
using Cartly.Core.Enumerations;

namespace Cartly.Core.ValueObjects;

/// <summary>
/// How many units of <see cref="To"/> one unit of <see cref="From"/> buys. The rate may be more
/// precise than either currency (5.4321 BRL per USD), which is why it's a type of its own and
/// never a <see cref="Money"/>. Converting rounds to the target currency as receipts do.
/// </summary>
/// <remarks>
/// There's no inverse: 1 / rate is rarely exact, so the reverse rate is created from its own
/// quote.
/// </remarks>
public sealed class ExchangeRate : ValueObject
{
    private ExchangeRate(Currency from, Currency to, decimal rate)
    {
        From = from;
        To = to;
        Rate = rate;
    }

    public Currency From { get; }

    public Currency To { get; }

    public decimal Rate { get; }

    /// <summary>
    /// A rate from the outside world: invalid unless it's more than zero and between two
    /// different currencies. The failure names no field; the caller knows which input it came
    /// from.
    /// </summary>
    public static Result<ExchangeRate> Create(Currency from, Currency to, decimal rate)
    {
        Guard.Against.Null(from);
        Guard.Against.Null(to);
        if (from == to)
        {
            return Result<ExchangeRate>.Invalid(
                new ValidationError
                {
                    ErrorMessage = "An exchange rate must be between two different currencies.",
                }
            );
        }
        if (rate <= 0)
        {
            return Result<ExchangeRate>.Invalid(
                new ValidationError { ErrorMessage = "An exchange rate must be more than zero." }
            );
        }
        return new ExchangeRate(from, to, rate);
    }

    /// <summary>
    /// <paramref name="money"/> in <see cref="To"/>, rounded to its minor units, halves away from
    /// zero. Converting an amount in any currency but <see cref="From"/> is a programming error,
    /// so it throws.
    /// </summary>
    public Money Convert(Money money)
    {
        Guard.Against.Null(money);
        if (money.Currency != From)
        {
            throw new InvalidOperationException(
                $"Can't convert {money.Currency.Code} with a {From.Code} to {To.Code} rate."
            );
        }
        return Money.Rounded(money.Amount * Rate, To);
    }

    public override string ToString() =>
        $"{From.Code}/{To.Code} {Rate.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return From;
        yield return To;
        yield return Rate;
    }
}
