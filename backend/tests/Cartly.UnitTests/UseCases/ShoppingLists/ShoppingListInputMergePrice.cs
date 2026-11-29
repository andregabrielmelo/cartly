using Cartly.Core.Enumerations;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UnitTests.UseCases.ShoppingLists;

public class ShoppingListInputMergePrice
{
    private static readonly Price Current = new(
        Money.Create(4.50m, Currency.BRL).Value,
        PriceBasis.LineTotal
    );

    [Fact]
    public void KeepsTheCurrentAmountGivenOnlyABasis()
    {
        var price = ShoppingListInput.MergePrice(null, PriceBasis.PerUnit, Current, Currency.BRL);

        price.Value.Amount.Amount.ShouldBe(4.50m);
        price.Value.Basis.ShouldBe(PriceBasis.PerUnit);
    }

    [Fact]
    public void KeepsTheCurrentBasisGivenOnlyAnAmount()
    {
        var price = ShoppingListInput.MergePrice(5m, null, Current, Currency.BRL);

        price.Value.Amount.Amount.ShouldBe(5m);
        price.Value.Basis.ShouldBe(PriceBasis.LineTotal);
    }

    [Fact]
    public void PricesPerUnitByDefault()
    {
        ShoppingListInput
            .MergePrice(5m, null, null, Currency.BRL)
            .Value.Basis.ShouldBe(PriceBasis.PerUnit);
    }

    [Fact]
    public void IsInvalidGivenOnlyABasisAndNoCurrentPrice()
    {
        ShoppingListInput
            .MergePrice(null, PriceBasis.LineTotal, null, Currency.BRL)
            .Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void IsInvalidOnPriceAmountGivenMoreDecimalsThanTheCurrencyHas()
    {
        var price = ShoppingListInput.MergePrice(1.234m, null, Current, Currency.BRL);

        price.Status.ShouldBe(ResultStatus.Invalid);
        // Money names no field; the use case knows the amount was the request's priceAmount.
        price.ValidationErrors.ShouldHaveSingleItem().Identifier.ShouldBe("priceAmount");
    }
}
