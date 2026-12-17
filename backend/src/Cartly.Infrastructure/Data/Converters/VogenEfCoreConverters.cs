using Cartly.Core.Aggregates.InvitationAggregate;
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
[EfCoreConverter<InvitationId>]
internal sealed partial class VogenEfCoreConverters;
