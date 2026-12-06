namespace Cartly.Infrastructure.Email.Templates;

/// <summary>
/// The email that invites someone to a shopping list. The link carries the invitation's token in
/// its fragment, so never log it (ADR 021).
/// </summary>
internal static class InvitationEmail
{
    public static string Subject(string inviterName, string listName) =>
        $"{inviterName} shared the list \"{listName}\" with you";

    public static string Body(
        string inviterName,
        string listName,
        string invitationLink,
        DateTimeOffset expiresAtUtc
    ) =>
        $"{inviterName} invited you to the shopping list \"{listName}\" on Cartly, where you can "
        + $"add, change and check items together.\n\nOpen the invitation:\n\n{invitationLink}\n\n"
        + $"It works once, for this email address, until {expiresAtUtc:yyyy-MM-dd HH:mm} UTC. "
        + Footer;

    public static string Html(
        string inviterName,
        string listName,
        string invitationLink,
        DateTimeOffset expiresAtUtc
    ) =>
        EmailLayout.WithButton(
            $"{inviterName} shared a list with you",
            $"{inviterName} invited you to the shopping list \"{listName}\" on Cartly, where you "
                + "can add, change and check items together. The invitation works once, for this "
                + $"email address, until {expiresAtUtc:yyyy-MM-dd HH:mm} UTC.",
            "Open the invitation",
            invitationLink,
            Footer
        );

    private const string Footer = "If you don't know who sent it, you can ignore this email.";
}
