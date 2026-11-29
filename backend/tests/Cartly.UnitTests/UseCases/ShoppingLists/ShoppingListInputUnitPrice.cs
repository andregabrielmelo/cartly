using Cartly.UseCases.ShoppingLists;

namespace Cartly.UnitTests.UseCases.ShoppingLists;

public class ShoppingListInputUnitPrice
{
    [Fact]
    public void IsAMoneyInTheListsCurrency()
    {
        var unitPrice = ShoppingListInput.UnitPrice(5.99m, Currency.BRL);

        unitPrice.Value.ShouldBe(Money.Create(5.99m, Currency.BRL).Value);
    }

    [Fact]
    public void IsNothingWhenNoneIsSent()
    {
        ShoppingListInput.UnitPrice(null, Currency.BRL).Value.ShouldBeNull();
    }

    [Fact]
    public void IsInvalidOnUnitPriceGivenMoreDecimalsThanTheCurrencyHas()
    {
        var unitPrice = ShoppingListInput.UnitPrice(1.234m, Currency.BRL);

        unitPrice.Status.ShouldBe(ResultStatus.Invalid);
        // Money names no field; the use case knows it was the request's unitPrice.
        unitPrice.ValidationErrors.ShouldHaveSingleItem().Identifier.ShouldBe("unitPrice");
    }
}
