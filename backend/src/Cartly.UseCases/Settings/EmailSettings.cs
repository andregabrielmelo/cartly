namespace Cartly.UseCases.Settings;

/// <summary>
/// The address the app's emails come from, read from the same <c>Mailserver</c> section as
/// Infrastructure's SMTP settings, so a use case that sends email doesn't need Infrastructure.
/// </summary>
public sealed class EmailSettings
{
    public const string SectionName = "Mailserver";

    public string FromAddress { get; set; } = string.Empty;
}
