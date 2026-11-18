using Cartly.Core.Aggregates.UserAggregate;
using Vogen;

namespace Cartly.Infrastructure.Data.Configurations;

[EfCoreConverter<UserId>]
[EfCoreConverter<UserName>]
internal sealed partial class VogenEfCoreConverters;
