namespace Cartly.UseCases.Interfaces;

/// <summary>
/// Hashes a secret token, such as an invitation's, into the value stored and looked up in its
/// place (ADR 021). The hash is keyed with a server-side secret, so a copy of the database alone
/// can't check whether a token found elsewhere is valid. The same token always gives the same
/// hash under the same key; changing the key makes every stored hash unreachable.
/// </summary>
public interface ITokenHasher
{
    byte[] Hash(string token);
}
