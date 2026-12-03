using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;
using Vogen;

namespace Cartly.Infrastructure.Data.Configurations;

[EfCoreConverter<UserId>]
[EfCoreConverter<UserName>]
[EfCoreConverter<ShoppingListId>]
[EfCoreConverter<ShoppingListItemId>]
[EfCoreConverter<ShoppingListName>]
[EfCoreConverter<ShoppingListItemName>]
[EfCoreConverter<StoreName>]
[EfCoreConverter<ShoppingListItemNote>]
[EfCoreConverter<ListInvitationId>]
internal sealed partial class VogenEfCoreConverters;
