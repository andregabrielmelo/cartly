namespace Cartly.Web.Endpoints.Users.UpdateUser;

public sealed class UpdateUserRequest
{
    /// <summary>Bound from the route - FastEndpoints lets route values override the body.</summary>
    public int Id { get; set; }

    public required string Name { get; set; }

    /// <summary>The local number. Leave it out to keep the saved one.</summary>
    public string? PhoneNumber { get; set; }

    /// <summary>E.164 country calling code, e.g. "+55". Leave it out to keep the saved one.</summary>
    public string? PhoneCountryCode { get; set; }

    /// <summary>Digits only. Leave it out to keep the saved one, or send it empty to remove it.</summary>
    public string? PhoneExtension { get; set; }
}
