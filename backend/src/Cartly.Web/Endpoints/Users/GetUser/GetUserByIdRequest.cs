using Cartly.Web.ResponseShaping;

namespace Cartly.Web.Endpoints.Users.GetUser;

public sealed class GetUserByIdRequest
{
    public int Id { get; set; }

    /// <summary>The properties to return, comma-separated; every property when empty.</summary>
    [BindFrom(ResponseShapingParameters.Fields)]
    public string? Fields { get; init; }
}
