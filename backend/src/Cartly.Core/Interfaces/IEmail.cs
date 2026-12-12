namespace Cartly.Core.Interfaces;

/// <summary>
/// An email the application sends, as data: who it goes to and what it says (names, ids, codes,
/// tokens), never its links or markup. Infrastructure picks its template, builds its links and
/// renders it (ADR 039).
/// </summary>
public interface IEmail
{
    /// <summary>The recipient's address.</summary>
    string To { get; }
}
