namespace Cartly.Web.ResponseShaping;

public static class HttpContextFieldsExtensions
{
    /// <summary>
    /// Writes only the properties of <typeparamref name="TRecord"/> that <paramref name="fields"/>
    /// names (and <c>id</c>, and the relations in <paramref name="alsoKeep"/>, the request's
    /// expansions) in this request's response. On a page, <typeparamref name="TRecord"/> is the
    /// item's record, and the page itself is written whole. Nothing changes when
    /// <paramref name="fields"/> is empty. Call it after the validator has checked the value.
    /// </summary>
    public static void SelectFields<TRecord>(
        this HttpContext httpContext,
        string? fields,
        params string[] alsoKeep
    )
    {
        if (!FieldsParameter.TryParse<TRecord>(fields, out var names) || names is null)
        {
            return;
        }
        httpContext.Features.Set(
            new FieldSelection(
                typeof(TRecord),
                new HashSet<string>(names.Concat(alsoKeep), StringComparer.Ordinal)
            )
        );
    }
}
