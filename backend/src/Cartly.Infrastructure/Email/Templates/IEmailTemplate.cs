using Cartly.Core.Interfaces;

namespace Cartly.Infrastructure.Email.Templates;

/// <summary>
/// What <see cref="LiquidEmailRenderer"/> needs to render a <typeparamref name="TEmail"/>: the folder of
/// its Liquid files and the values they read besides the email's own properties, such as its link.
/// One per email, registered in <c>InfrastructureServiceExtensions</c>.
/// </summary>
public interface IEmailTemplate<in TEmail>
    where TEmail : IEmail
{
    /// <summary>The folder under <c>Email/Templates</c> with the email's Liquid files.</summary>
    string Name { get; }

    /// <summary>
    /// The values the Liquid files read besides <paramref name="email"/>'s properties. Links are
    /// built here, in C#, so a code or token always goes in the fragment (ADR 021).
    /// </summary>
    IReadOnlyDictionary<string, string> Values(TEmail email);
}
