using Cartly.Core.Aggregates.ShoppingListAggregate;
using static Cartly.UnitTests.Core.ShoppingListAggregate.TestLists;

namespace Cartly.UnitTests.Core.ShoppingListAggregate;

public class ShoppingListChangeCurrency
{
    [Fact]
    public void ChangesWhileNoItemHasAPriceAndDropsTheBudget()
    {
        var list = Active(budget: 100m);
        Add(list, "Salt");

        list.ChangeCurrency(Currency.USD, Now).IsSuccess.ShouldBeTrue();

        list.Currency.ShouldBe(Currency.USD);
        list.Budget.ShouldBeNull();
    }

    [Fact]
    public void RefusesOnceAnItemHasAPrice()
    {
        var list = Active();
        Add(list, "Milk", price: 4.50m);

        list.ChangeCurrency(Currency.USD, Now).Status.ShouldBe(ResultStatus.Conflict);
        list.Currency.ShouldBe(Currency.BRL);
    }
}
