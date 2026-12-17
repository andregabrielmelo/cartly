using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Ardalis.GuardClauses;

namespace Cartly.Core.ValueObjects;

/// <summary>
/// The address of a mailbox, <c>local-part@domain</c>. The domain says which host delivers the
/// mail; the local part names the mailbox there, and only that host may interpret it, so a
/// <c>+tag</c> or a dot is never removed. The local part is kept as it was typed and mail goes to
/// it that way. Equality ignores case in both parts, so Ada@example.com and ada@example.com are
/// one person, as they are to ASP.NET Core Identity's unique index.
/// </summary>
/// <remarks>
/// The syntax is the everyday part of RFC 5321's <c>Mailbox</c>: a dotted local part and a domain
/// name of at least two labels, all ASCII (an internationalized domain in its <c>xn--</c> form).
/// It leaves out what the RFCs allow and sign-up forms don't meet: quoted local parts, comments,
/// address literals (<c>ada@[192.0.2.1]</c>) and non-ASCII characters. The frontend's
/// <c>email()</c> validator follows the same rule, except that it accepts a domain with no dot.
/// A valid address may still not exist; only the confirmation email proves it does.
/// See <see href="https://www.rfc-editor.org/rfc/rfc5321#section-4.1.2">RFC 5321, 4.1.2</see>
/// for the syntax, <see href="https://www.rfc-editor.org/rfc/rfc5321#section-4.5.3.1">4.5.3.1</see>
/// and <see href="https://www.rfc-editor.org/errata/eid1690">RFC 3696's erratum 1690</see> for the
/// lengths, and <see href="https://www.rfc-editor.org/rfc/rfc5321#section-2.4">2.4</see> for case.
/// </remarks>
[JsonConverter(typeof(AddressJsonConverter))]
public sealed partial class EmailAddress : ValueObject
{
    /// <summary>The longest address SMTP can carry: a 256-octet path without its angle brackets.</summary>
    public const int MaxLength = 254;

    public const int MaxLocalPartLength = 64;

    public const string InvalidMessage = "The email address is invalid.";

    // The only place the rules are: Create, TryCreate and the JSON converter all come through here.
    // No message repeats the address, since exceptions are logged.
    private EmailAddress(string address)
    {
        Guard.Against.Null(address);

        var trimmed = address.Trim();
        if (trimmed.Length > MaxLength)
        {
            throw new ArgumentException(
                $"An email address can't have more than {MaxLength} characters.",
                nameof(address)
            );
        }

        var at = trimmed.IndexOf('@', StringComparison.Ordinal);
        if (at < 0)
        {
            throw new ArgumentException("An email address must have an @.", nameof(address));
        }

        var localPart = trimmed[..at];
        if (localPart.Length > MaxLocalPartLength || !LocalPartPattern().IsMatch(localPart))
        {
            throw new ArgumentException(
                "The part before the @ is missing or invalid.",
                nameof(address)
            );
        }

        var domain = trimmed[(at + 1)..].ToLowerInvariant();
        if (!DomainPattern().IsMatch(domain))
        {
            throw new ArgumentException("The domain is missing or invalid.", nameof(address));
        }

        LocalPart = localPart;
        Domain = domain;
    }

    /// <summary>The mailbox at <see cref="Domain"/>, as it was typed.</summary>
    public string LocalPart { get; }

    /// <summary>The domain name, lower-cased: DNS ignores case.</summary>
    public string Domain { get; }

    /// <summary>The whole address, as mail is sent to it.</summary>
    public string Address => $"{LocalPart}@{Domain}";

    /// <summary>
    /// An address already known to be valid, such as a stored one. Input nothing has checked goes
    /// through <see cref="TryCreate"/> (ADR 045).
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The address is invalid. The message names the broken rule and leaves the address out.
    /// </exception>
    public static EmailAddress Create(string address) => new(address);

    /// <summary>
    /// An address a user typed, without the spaces around it: false when it's missing or invalid.
    /// </summary>
    public static bool TryCreate(string? input, [NotNullWhen(true)] out EmailAddress? email)
    {
        email = null;
        if (input is null)
        {
            return false;
        }

        try
        {
            email = new EmailAddress(input);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public override string ToString() => Address;

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return LocalPart.ToUpperInvariant();
        yield return Domain;
    }

    // RFC 5321's Dot-string: atoms of RFC 5322's atext, joined by single dots.
    [GeneratedRegex(@"\A[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+(\.[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*\z")]
    private static partial Regex LocalPartPattern();

    // Labels of 1 to 63 letters, digits and inner hyphens; the last (the top-level domain) is
    // never all digits (RFC 3696, 2), which also refuses an IPv4 address.
    [GeneratedRegex(
        @"\A([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+(?![0-9]+\z)[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\z"
    )]
    private static partial Regex DomainPattern();

    // Written as one string, so cached results read back through the same rules.
    private sealed class AddressJsonConverter : JsonConverter<EmailAddress>
    {
        public override EmailAddress Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options
        ) =>
            TryCreate(reader.GetString(), out var email)
                ? email
                : throw new JsonException(InvalidMessage);

        public override void Write(
            Utf8JsonWriter writer,
            EmailAddress value,
            JsonSerializerOptions options
        ) => writer.WriteStringValue(value.Address);
    }
}
