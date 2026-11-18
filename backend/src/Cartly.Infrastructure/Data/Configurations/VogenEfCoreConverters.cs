using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Vogen;

namespace Cartly.Infrastructure.Data.Configurations;

[EfCoreConverter<UserId>]
[EfCoreConverter<UserName>]
[EfCoreConverter<ShoppingListId>]
[EfCoreConverter<ShoppingListItemId>]
[EfCoreConverter<ShoppingListName>]
[EfCoreConverter<ItemName>]
[EfCoreConverter<StoreName>]
[EfCoreConverter<ItemNote>]
internal sealed partial class VogenEfCoreConverters;
