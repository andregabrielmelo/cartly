using System.Net;

namespace Cartly.Infrastructure.Email.Templates;

/// <summary>
/// The HTML part every email shares: a heading, a paragraph, then a button or a code, and a
/// footer, in the table layout and inline styles email clients render (no engine, ADR 031). Every
/// value is HTML-encoded here, so templates pass plain text, user input (list and user names)
/// included. The plain-text body stays the alternative for clients that don't show HTML.
/// </summary>
internal static class EmailLayout
{
    /// <summary>A message with a button to <paramref name="link"/>, also written out below it.</summary>
    public static string WithButton(
        string heading,
        string paragraph,
        string buttonLabel,
        string link,
        string footer
    )
    {
        var href = Encode(link);
        var label = Encode(buttonLabel);
        return Page(
            heading,
            paragraph,
            $"""
            <p style="margin:24px 0;"><a href="{href}" style="display:inline-block;padding:12px 20px;border-radius:8px;background:#171717;color:#fafafa;font-weight:600;text-decoration:none;">{label}</a></p>
            <p style="margin:0 0 16px;font-size:13px;color:#737373;">Or paste this link into your browser:<br><a href="{href}" style="color:#737373;word-break:break-all;">{href}</a></p>
            """,
            footer
        );
    }

    /// <summary>A message that shows <paramref name="code"/> to type in.</summary>
    public static string WithCode(string heading, string paragraph, string code, string footer)
    {
        var shown = Encode(code);
        return Page(
            heading,
            paragraph,
            $"""
            <p style="margin:24px 0;font-family:ui-monospace,Menlo,Consolas,monospace;font-size:20px;letter-spacing:2px;word-break:break-all;">{shown}</p>
            """,
            footer
        );
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    private static string Page(string heading, string paragraph, string action, string footer)
    {
        var title = Encode(heading);
        var text = Encode(paragraph);
        var note = Encode(footer);
        return $"""
            <!doctype html>
            <html lang="en">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>{title}</title></head>
            <body style="margin:0;padding:0;background:#f5f5f5;">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f5f5f5;">
            <tr><td align="center" style="padding:32px 16px;">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:480px;background:#ffffff;border-radius:12px;">
            <tr><td style="padding:32px;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,sans-serif;font-size:15px;line-height:1.5;color:#171717;">
            <p style="margin:0 0 24px;font-size:18px;font-weight:700;">Cartly</p>
            <h1 style="margin:0 0 16px;font-size:20px;font-weight:600;">{title}</h1>
            <p style="margin:0;">{text}</p>
            {action}
            <p style="margin:24px 0 0;font-size:13px;color:#737373;">{note}</p>
            </td></tr>
            </table>
            </td></tr>
            </table>
            </body>
            </html>
            """;
    }
}
