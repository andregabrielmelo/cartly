namespace Cartly.Web.ResponseShaping;

/// <summary>
/// The query parameters that shape a GET's response (ADR 039): <c>fields</c> picks the resource's
/// properties, and <c>expand</c> adds documented relations.
/// </summary>
public static class ResponseShapingParameters
{
    public const string Fields = "fields";
    public const string Expand = "expand";
}
