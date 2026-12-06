using Cartly.IntegrationTests.Data;
using Cartly.UseCases.Interfaces;

namespace Cartly.IntegrationTests.Email;

/// <summary>
/// The invitation email Infrastructure builds for a use case: its template, and a link to the
/// web app with the token in the fragment only (ADR 021).
/// </summary>
public class EmailNotificationServiceSendInvitation(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    [Fact]
    public async Task LinksToTheWebAppWithTheTokenInTheFragment()
    {
        var to = $"bea-{Guid.NewGuid():N}@example.com";

        await Services
            .GetRequiredService<IEmailNotificationService>()
            .SendInvitationAsync(
                new InvitationEmailModel(
                    to,
                    "Ada",
                    "Party",
                    "tok_en-1",
                    new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero)
                ),
                TestContext.Current.CancellationToken
            );

        var sent = Emails.Sent.Last(email => email.To == to);
        sent.Subject.ShouldBe("Ada shared the list \"Party\" with you");
        sent.Body.ShouldContain("2026-12-06 12:00 UTC");
        Emails
            .LastLinkTo(to)
            .ToString()
            .ShouldBe($"{PostgresDatabaseFixture.ClientUrl}/invite#t=tok_en-1");
        sent.Html.ShouldNotBeNull();
        sent.Html.ShouldContain(
            $"href=\"{PostgresDatabaseFixture.ClientUrl}/invite#t=tok_en-1\"",
            Case.Sensitive
        );
    }

    [Fact]
    public async Task EncodesTheNamesInTheHtmlBody()
    {
        var to = $"bea-{Guid.NewGuid():N}@example.com";

        await Services
            .GetRequiredService<IEmailNotificationService>()
            .SendInvitationAsync(
                new InvitationEmailModel(
                    to,
                    "<b>Ada</b>",
                    "<script>alert(1)</script>",
                    "token",
                    new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero)
                ),
                TestContext.Current.CancellationToken
            );

        var html = Emails.Sent.Last(email => email.To == to).Html;
        html.ShouldNotBeNull();
        html.ShouldNotContain("<script>", Case.Insensitive);
        html.ShouldNotContain("<b>", Case.Insensitive);
        html.ShouldContain("&lt;script&gt;alert(1)&lt;/script&gt;", Case.Sensitive);
        html.ShouldContain("&lt;b&gt;Ada&lt;/b&gt;", Case.Sensitive);
    }
}
