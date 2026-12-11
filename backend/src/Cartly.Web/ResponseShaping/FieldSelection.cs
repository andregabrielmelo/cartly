namespace Cartly.Web.ResponseShaping;

/// <summary>
/// The properties of <paramref name="Resource"/> a request asked for with <c>fields</c>, by their
/// JSON names. Kept as a request feature (<see cref="HttpContextFieldsExtensions.SelectFields{TRecord}"/>)
/// and applied when the response is written (<see cref="SparseFieldsModifier"/>).
/// </summary>
public sealed record FieldSelection(Type Resource, IReadOnlySet<string> Names);
