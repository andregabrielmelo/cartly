using Ardalis.GuardClauses;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// A shopping list and its items: the aggregate root, and the unit of consistency. Every change
/// goes through a method here, and every method touches <see cref="UpdatedAtUtc"/>, so any change
/// (even to one item) updates the list's row and its <see cref="Version"/>. That version stands
/// for the whole aggregate, and two writes that race are always detected (ADR 020).
/// </summary>
/// <remarks>
/// Lifecycle: <see cref="ListStatus.Active"/> → <see cref="Complete"/> →
/// <see cref="ListStatus.Completed"/> (the history), with <see cref="Reopen"/> back;
/// <see cref="Archive"/> and <see cref="Restore"/> set a list aside and bring it back. Check and
/// uncheck are absolute, never toggles, so repeating one is harmless.
/// </remarks>
public class ShoppingList : EntityBase<ShoppingList, ShoppingListId>, IAggregateRoot
{
    public const int MaxItems = 500;

    public const int MaxMembers = 50;

    // Positions closer than this are rebalanced before a move, so midpoints stay distinct.
    private const double MinPositionGap = 1e-9;

    private readonly List<ShoppingListItem> _items = [];

    private readonly List<ShoppingListMember> _members = [];

    // For EF Core.
    private ShoppingList() { }

    private ShoppingList(
        ShoppingListId id,
        UserId ownerId,
        ShoppingListName name,
        Currency currency,
        DateTimeOffset now
    )
    {
        Id = id;
        OwnerId = ownerId;
        Name = name;
        Currency = currency;
        Status = ListStatus.Active;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public UserId OwnerId { get; private set; }

    public ShoppingListName Name { get; private set; }

    public StoreName? Store { get; private set; }

    public Currency Currency { get; private set; } = Currency.BRL;

    /// <summary>The budget's amount in <see cref="Currency"/>; see <see cref="Budget"/>.</summary>
    public decimal? BudgetAmount { get; private set; }

    public ListStatus Status { get; private set; } = ListStatus.Active;

    /// <summary>The status an archived list returns to when restored.</summary>
    public ListStatus? ArchivedFrom { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public UserId? CompletedBy { get; private set; }

    /// <summary>The day of the trip, in the shopper's own calendar; what the history sorts by.</summary>
    public DateOnly? ShoppedOn { get; private set; }

    /// <summary>The row version (Postgres <c>xmin</c>), sent to clients as the list's ETag.</summary>
    public uint Version { get; private set; }

    public IReadOnlyCollection<ShoppingListItem> Items => _items.AsReadOnly();

    public IReadOnlyCollection<ShoppingListMember> Members => _members.AsReadOnly();

    public Money? Budget => BudgetAmount is { } amount ? Money.Rounded(amount, Currency) : null;

    public ShoppingListTotals Totals => ShoppingListTotals.For(_items, Currency, Budget);

    public bool IsOwnedBy(UserId? userId) => userId is { } id && OwnerId == id;

    /// <summary>The role <paramref name="userId"/> has on the list, or null when they have none.</summary>
    public ListRole? RoleOf(UserId? userId)
    {
        if (userId is not { } id)
        {
            return null;
        }
        if (OwnerId == id)
        {
            return ListRole.Owner;
        }
        return _members.FirstOrDefault(member => member.UserId == id)?.Role;
    }

    /// <summary>
    /// Shares the list with <paramref name="userId"/>. Idempotent: someone who already has a role
    /// keeps it, so accepting a second invitation never changes a role.
    /// </summary>
    public Result AddMember(UserId userId, ListRole role, DateTimeOffset now)
    {
        Guard.Against.EnumOutOfRange(role);
        if (!role.IsMemberRole)
        {
            throw new ArgumentException("A member is an editor or a viewer.", nameof(role));
        }
        if (RoleOf(userId) is not null)
        {
            return Result.Success();
        }
        if (_members.Count >= MaxMembers)
        {
            return Result.Conflict(ShoppingListErrors.TooManyMembers);
        }
        _members.Add(new ShoppingListMember(Id, userId, role, now));
        Touch(now);
        return Result.Success();
    }

    public Result ChangeMemberRole(UserId userId, ListRole role, DateTimeOffset now)
    {
        Guard.Against.EnumOutOfRange(role);
        if (!role.IsMemberRole)
        {
            return Result.Invalid(new ValidationError("role", ShoppingListErrors.NotAMemberRole));
        }
        if (_members.FirstOrDefault(member => member.UserId == userId) is not { } member)
        {
            return Result.NotFound(ShoppingListErrors.MemberNotFound);
        }
        member.ChangeRole(role);
        Touch(now);
        return Result.Success();
    }

    /// <summary>
    /// Takes a member off the list, whether the owner removes them or they leave. Removing
    /// someone who isn't a member succeeds; the owner can't be removed.
    /// </summary>
    public Result RemoveMember(UserId userId, DateTimeOffset now)
    {
        if (OwnerId == userId)
        {
            return Result.Conflict(ShoppingListErrors.OwnerCannotLeave);
        }
        if (_members.FirstOrDefault(member => member.UserId == userId) is not { } member)
        {
            return Result.Success();
        }
        _members.Remove(member);
        Touch(now);
        return Result.Success();
    }

    public static Result<ShoppingList> Create(
        UserId ownerId,
        ShoppingListName name,
        Currency currency,
        StoreName? store,
        decimal? budget,
        DateTimeOffset now
    )
    {
        Guard.Against.Null(currency);
        var list = new ShoppingList(ShoppingListId.New(), ownerId, name, currency, now)
        {
            Store = store,
        };
        var budgetResult = list.SetBudget(budget, now);
        return budgetResult.IsSuccess ? list : budgetResult.Map(_ => list);
    }

    public Result Rename(ShoppingListName name, DateTimeOffset now)
    {
        if (Status != ListStatus.Active)
        {
            return Result.Conflict(ShoppingListErrors.NotActive);
        }
        Name = name;
        Touch(now);
        return Result.Success();
    }

    public Result SetStore(StoreName? store, DateTimeOffset now)
    {
        if (Status != ListStatus.Active)
        {
            return Result.Conflict(ShoppingListErrors.NotActive);
        }
        Store = store;
        Touch(now);
        return Result.Success();
    }

    /// <summary>Sets the budget, in the list's currency, or removes it with <c>null</c>.</summary>
    public Result SetBudget(decimal? amount, DateTimeOffset now)
    {
        if (Status != ListStatus.Active)
        {
            return Result.Conflict(ShoppingListErrors.NotActive);
        }
        if (amount is { } value)
        {
            if (value <= 0)
            {
                return Result.Invalid(
                    new ValidationError("budget", ShoppingListErrors.BudgetNotPositive)
                );
            }
            var money = Money.Create(value, Currency, "budget");
            if (!money.IsSuccess)
            {
                return Result.Invalid([.. money.ValidationErrors]);
            }
        }
        BudgetAmount = amount;
        Touch(now);
        return Result.Success();
    }

    /// <summary>
    /// Changes the currency while no item has a price, so no amount is ever converted silently.
    /// A budget is removed too, for the same reason; set a new one in the new currency.
    /// </summary>
    public Result ChangeCurrency(Currency currency, DateTimeOffset now)
    {
        Guard.Against.Null(currency);
        if (Status != ListStatus.Active)
        {
            return Result.Conflict(ShoppingListErrors.NotActive);
        }
        if (currency == Currency)
        {
            return Result.Success();
        }
        if (_items.Any(item => item.HasPrice))
        {
            return Result.Conflict(ShoppingListErrors.CurrencyLocked);
        }
        Currency = currency;
        BudgetAmount = null;
        Touch(now);
        return Result.Success();
    }

    /// <summary>
    /// Adds an item at the end of the list. Idempotent on the id: adding an item that's already
    /// there (a retried request) returns it unchanged.
    /// </summary>
    public Result<ShoppingListItem> AddItem(
        ShoppingListItemId id,
        ItemName name,
        ItemCategory category,
        ItemNote? note,
        Quantity? quantity,
        ItemPrice? price,
        UserId addedBy,
        DateTimeOffset now
    )
    {
        Guard.Against.EnumOutOfRange(category);
        if (FindItem(id) is { } existing)
        {
            return existing;
        }
        if (Status != ListStatus.Active)
        {
            return Result<ShoppingListItem>.Conflict(ShoppingListErrors.NotActive);
        }
        if (_items.Count >= MaxItems)
        {
            return Result<ShoppingListItem>.Conflict(ShoppingListErrors.TooManyItems);
        }
        EnsureCurrency(price);

        var position = _items.Count == 0 ? 1d : _items.Max(item => item.Position) + 1d;
        var item = new ShoppingListItem(id, Id, name, category, position, addedBy, now);
        item.SetNote(note);
        item.SetQuantityAndPrice(quantity, price);
        _items.Add(item);
        Touch(now);
        return item;
    }

    /// <summary>
    /// Edits an item's fields, like a PATCH. A completed list takes only corrections to the
    /// quantity and price, since prices are often entered later from the receipt.
    /// </summary>
    public Result<ShoppingListItem> UpdateItem(
        ShoppingListItemId id,
        ItemChanges changes,
        DateTimeOffset now
    )
    {
        Guard.Against.Null(changes);
        if (Status == ListStatus.Archived)
        {
            return Result<ShoppingListItem>.Conflict(ShoppingListErrors.Archived);
        }
        if (FindItem(id) is not { } item)
        {
            return Result<ShoppingListItem>.NotFound(ShoppingListErrors.ItemNotFound);
        }
        if (Status == ListStatus.Completed && changes.ChangesDescription)
        {
            return Result<ShoppingListItem>.Conflict(ShoppingListErrors.CompletedListCorrections);
        }

        var quantity = changes.ClearQuantity ? null : changes.Quantity ?? item.Quantity;
        var price = NewPrice(item, changes);
        if (!price.IsSuccess)
        {
            return price.Map(_ => item);
        }

        if (changes.Name is { } name)
        {
            item.Rename(name);
        }
        if (changes.Category is { } category)
        {
            item.Categorize(category);
        }
        if (changes.ClearNote)
        {
            item.SetNote(null);
        }
        else if (changes.Note is { } note)
        {
            item.SetNote(note);
        }
        item.SetQuantityAndPrice(quantity, price.Value);
        Touch(now);
        return item;
    }

    /// <summary>Removes an item. Removing one that's already gone succeeds, so a retry is harmless.</summary>
    public Result RemoveItem(ShoppingListItemId id, DateTimeOffset now)
    {
        if (FindItem(id) is not { } item)
        {
            return Result.Success();
        }
        if (Status != ListStatus.Active)
        {
            return Result.Conflict(ShoppingListErrors.NotActive);
        }
        _items.Remove(item);
        Touch(now);
        return Result.Success();
    }

    /// <summary>
    /// Checks or unchecks an item: in the cart or to buy on an active list, bought or not on a
    /// completed one (a correction). Absolute, so sending it twice changes nothing.
    /// </summary>
    public Result<ShoppingListItem> SetItemChecked(
        ShoppingListItemId id,
        bool isChecked,
        UserId actor,
        DateTimeOffset now
    )
    {
        if (Status == ListStatus.Archived)
        {
            return Result<ShoppingListItem>.Conflict(ShoppingListErrors.Archived);
        }
        if (FindItem(id) is not { } item)
        {
            return Result<ShoppingListItem>.NotFound(ShoppingListErrors.ItemNotFound);
        }
        item.SetState(ItemState.For(isChecked, Status), actor, now);
        Touch(now);
        return item;
    }

    /// <summary>
    /// Moves an item to just after <paramref name="afterId"/>, or to the top when it's null. The
    /// item takes the midpoint of its new neighbors' positions, so no other item changes, unless
    /// they're too close and the list is renumbered first.
    /// </summary>
    public Result MoveItem(ShoppingListItemId id, ShoppingListItemId? afterId, DateTimeOffset now)
    {
        if (Status != ListStatus.Active)
        {
            return Result.Conflict(ShoppingListErrors.NotActive);
        }
        if (FindItem(id) is not { } item)
        {
            return Result.NotFound(ShoppingListErrors.ItemNotFound);
        }
        if (afterId == id)
        {
            return Result.Success();
        }
        var after = afterId is { } afterItemId ? FindItem(afterItemId) : null;
        if (afterId is not null && after is null)
        {
            return Result.NotFound(ShoppingListErrors.ItemNotFound);
        }

        var position = PositionAfter(item, after);
        if (position is null)
        {
            Renumber();
            position = PositionAfter(item, after);
        }
        item.MoveTo(position!.Value);
        Touch(now);
        return Result.Success();
    }

    /// <summary>
    /// Finishes the trip: items in the cart were bought, and the rest weren't. With
    /// <paramref name="carryOver"/>, the items not bought are also copied to a new active list,
    /// which is returned to be saved (otherwise <c>null</c>).
    /// </summary>
    public Result<ShoppingList?> Complete(
        DateOnly shoppedOn,
        bool carryOver,
        UserId actor,
        DateTimeOffset now
    )
    {
        if (Status != ListStatus.Active)
        {
            return Result<ShoppingList?>.Conflict(ShoppingListErrors.NotActive);
        }
        if (!_items.Any(item => item.State == ItemState.InCart))
        {
            return Result<ShoppingList?>.Conflict(ShoppingListErrors.NothingInCart);
        }

        foreach (var item in _items)
        {
            item.SetState(ItemState.For(item.State.IsChecked, ListStatus.Completed), actor, now);
        }
        Status = ListStatus.Completed;
        ShoppedOn = shoppedOn;
        CompletedAtUtc = now;
        CompletedBy = actor;
        Touch(now);

        var notBought = _items.Where(item => item.State == ItemState.NotPurchased).ToList();
        if (!carryOver || notBought.Count == 0)
        {
            return Result<ShoppingList?>.Success(null);
        }
        return CopyOf(OwnerId, notBought, actor, now);
    }

    /// <summary>Takes a completed list out of the history and back to shopping.</summary>
    public Result Reopen(DateTimeOffset now)
    {
        if (Status != ListStatus.Completed)
        {
            return Result.Conflict(ShoppingListErrors.NotCompleted);
        }
        foreach (var item in _items)
        {
            item.SetState(
                ItemState.For(item.State.IsChecked, ListStatus.Active),
                item.CheckedBy ?? OwnerId,
                now
            );
        }
        Status = ListStatus.Active;
        ShoppedOn = null;
        CompletedAtUtc = null;
        CompletedBy = null;
        Touch(now);
        return Result.Success();
    }

    /// <summary>Sets the list aside, out of the active lists and the history. Idempotent.</summary>
    public Result Archive(DateTimeOffset now)
    {
        if (Status == ListStatus.Archived)
        {
            return Result.Success();
        }
        ArchivedFrom = Status;
        Status = ListStatus.Archived;
        Touch(now);
        return Result.Success();
    }

    /// <summary>Brings an archived list back to where it was. Idempotent.</summary>
    public Result Restore(DateTimeOffset now)
    {
        if (Status != ListStatus.Archived)
        {
            return Result.Success();
        }
        Status = ArchivedFrom ?? ListStatus.Active;
        ArchivedFrom = null;
        Touch(now);
        return Result.Success();
    }

    /// <summary>
    /// "Shop this again": a new active list for <paramref name="owner"/> with the same name,
    /// store, currency, budget and items, every item to buy again.
    /// </summary>
    public ShoppingList Duplicate(UserId owner, DateTimeOffset now) =>
        CopyOf(owner, _items, owner, now);

    private ShoppingList CopyOf(
        UserId owner,
        IEnumerable<ShoppingListItem> items,
        UserId addedBy,
        DateTimeOffset now
    )
    {
        var copy = new ShoppingList(ShoppingListId.New(), owner, Name, Currency, now)
        {
            Store = Store,
            BudgetAmount = BudgetAmount,
        };
        foreach (var item in items.OrderBy(item => item.Position))
        {
            copy._items.Add(item.CopyTo(copy.Id, Currency, addedBy, now));
        }
        return copy;
    }

    private ShoppingListItem? FindItem(ShoppingListItemId id) =>
        _items.FirstOrDefault(item => item.Id == id);

    private Result<ItemPrice?> NewPrice(ShoppingListItem item, ItemChanges changes)
    {
        if (changes.ClearPrice)
        {
            return Result<ItemPrice?>.Success(null);
        }
        var current = item.PriceIn(Currency);
        if (changes.PriceAmount is null && changes.PriceBasis is null)
        {
            return current;
        }
        var amount = changes.PriceAmount ?? current?.Amount.Amount;
        if (amount is null)
        {
            return Result<ItemPrice?>.Invalid(
                new ValidationError("priceAmount", "A price needs an amount.")
            );
        }
        var money = Money.Create(amount.Value, Currency, "priceAmount");
        if (!money.IsSuccess)
        {
            return money.Map(_ => (ItemPrice?)null);
        }
        var basis = changes.PriceBasis ?? current?.Basis ?? PriceBasis.PerUnit;
        return new ItemPrice(money.Value, basis);
    }

    private void EnsureCurrency(ItemPrice? price)
    {
        if (price is not null && price.Amount.Currency != Currency)
        {
            throw new InvalidOperationException(
                $"An item's price must be in the list's currency, {Currency.Code}."
            );
        }
    }

    private double? PositionAfter(ShoppingListItem item, ShoppingListItem? after)
    {
        var others = _items.Where(other => other != item).OrderBy(other => other.Position).ToList();
        if (others.Count == 0)
        {
            return 1d;
        }
        if (after is null)
        {
            return others[0].Position - 1d;
        }
        var index = others.IndexOf(after);
        if (index == others.Count - 1)
        {
            return after.Position + 1d;
        }
        var next = others[index + 1].Position;
        return next - after.Position < MinPositionGap ? null : (after.Position + next) / 2d;
    }

    private void Renumber()
    {
        var position = 1d;
        foreach (var item in _items.OrderBy(item => item.Position))
        {
            item.MoveTo(position++);
        }
    }

    // Strictly increasing, so every change updates the list's row (and its version) even when
    // the clock hasn't moved since the last one. A microsecond is the smallest step Postgres keeps.
    private void Touch(DateTimeOffset now) =>
        UpdatedAtUtc = now > UpdatedAtUtc ? now : UpdatedAtUtc.AddMicroseconds(1);
}
