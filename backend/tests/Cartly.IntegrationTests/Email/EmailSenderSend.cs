using System.Text.RegularExpressions;
using Cartly.Core.Interfaces;
using Cartly.Infrastructure.Email;
using Cartly.Infrastructure.Email.Templates;
using Cartly.Infrastructure.Email.Templates.EmailConfirmation;
using Cartly.Infrastructure.Email.Templates.PasswordReset;
using Cartly.IntegrationTests.Data;
using Cartly.UseCases.Invitations.CreateInvitation;
using Fluid;

namespace Cartly.IntegrationTests.Email;

/// <summary>
/// The emails as <see cref="IEmailSender"/> renders them from their Liquid templates: each one's
/// subject, bodies and link to the web app, with codes and tokens in the fragment only (ADR 021),
/// every value HTML-encoded in the HTML part, and a template for every email (ADR 039).
/// </summary>
public partial class EmailSenderSend(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private static readonly DateTimeOffset ExpiresAt = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private static string NewAddress() => $"bea-{Guid.NewGuid():N}@example.com";

    private Task SendAsync<TEmail>(TEmail email)
        where TEmail : IEmail =>
        Services
            .GetRequiredService<IEmailSender>()
            .SendAsync(email, TestContext.Current.CancellationToken);

    [Fact]
    public async Task LinksToTheWebAppWithTheTokenInTheFragment()
    {
        var to = NewAddress();

        await SendAsync(new InvitationEmail(to, "Ada", "Party", "tok_en-1", ExpiresAt));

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
    public async Task WrapsTheHtmlInTheLayoutTitledWithTheSubject()
    {
        var to = NewAddress();

        await SendAsync(new InvitationEmail(to, "Ada", "Party", "token", ExpiresAt));

        var html = Emails.Sent.Last(email => email.To == to).Html;
        html.ShouldNotBeNull();
        html.ShouldStartWith("<!doctype html>");
        html.ShouldContain(
            "<title>Ada shared the list &quot;Party&quot; with you</title>",
            Case.Sensitive
        );
        // The body enters the layout as markup, not as encoded text.
        html.ShouldContain("<h1 style=", Case.Sensitive);
        html.ShouldContain("Open the invitation</a>", Case.Sensitive);
    }

    [Fact]
    public async Task EncodesTheNamesInTheHtmlBody()
    {
        var to = NewAddress();

        await SendAsync(
            new InvitationEmail(to, "<b>Ada</b>", "<script>alert(1)</script>", "token", ExpiresAt)
        );

        var html = Emails.Sent.Last(email => email.To == to).Html;
        html.ShouldNotBeNull();
        html.ShouldNotContain("<script>", Case.Insensitive);
        html.ShouldNotContain("<b>", Case.Insensitive);
        html.ShouldContain("&lt;script&gt;alert(1)&lt;/script&gt;", Case.Sensitive);
        html.ShouldContain("&lt;b&gt;Ada&lt;/b&gt;", Case.Sensitive);
    }

    [Fact]
    public async Task KeepsAccentedLettersReadableAndTheTextPartUnencoded()
    {
        var to = NewAddress();

        await SendAsync(new InvitationEmail(to, "João", "Pão & Café", "token", ExpiresAt));

        var sent = Emails.Sent.Last(email => email.To == to);
        sent.Subject.ShouldBe("João shared the list \"Pão & Café\" with you");
        sent.Body.ShouldContain("João invited you to the shopping list \"Pão & Café\"");
        sent.Html.ShouldNotBeNull();
        sent.Html.ShouldContain("João invited you to the shopping list", Case.Sensitive);
        sent.Html.ShouldContain("Pão &amp; Café", Case.Sensitive);
    }

    [Fact]
    public async Task LinksTheConfirmationToConfirmEmailWithTheUserAndCodeInTheFragment()
    {
        var to = NewAddress();

        await SendAsync(new EmailConfirmationEmail(to, UserId.From(42), "c0de_-"));

        var sent = Emails.Sent.Last(email => email.To == to);
        sent.Subject.ShouldBe("Confirm your email");
        sent.Body.ShouldStartWith("Welcome! Confirm your email address");
        Emails
            .LastLinkTo(to)
            .ToString()
            .ShouldBe(
                $"{PostgresDatabaseFixture.ClientUrl}/auth/confirm-email#userId=42&code=c0de_-"
            );
        sent.Html.ShouldNotBeNull();
        sent.Html.ShouldContain("Confirm email</a>", Case.Sensitive);
    }

    [Fact]
    public async Task LinksThePasswordResetToResetPasswordWithTheEmailAndCodeInTheFragment()
    {
        var to = NewAddress();

        await SendAsync(new PasswordResetEmail(to, "c0de"));

        var sent = Emails.Sent.Last(email => email.To == to);
        sent.Subject.ShouldBe("Reset your password");
        var link = Emails.LastLinkTo(to);
        link.GetLeftPart(UriPartial.Path)
            .ShouldBe($"{PostgresDatabaseFixture.ClientUrl}/auth/reset-password");
        Uri.UnescapeDataString(link.Fragment).ShouldBe($"#email={to}&code=c0de");
        sent.Html.ShouldNotBeNull();
        sent.Html.ShouldContain("Choose a new password</a>", Case.Sensitive);
    }

    [Fact]
    public void EveryEmailHasARegisteredTemplate()
    {
        var emails = new[]
        {
            typeof(IEmail).Assembly,
            typeof(InvitationEmail).Assembly,
            typeof(EmailSender).Assembly,
        }
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(typeof(IEmail).IsAssignableFrom)
            .ToList();

        emails.ShouldNotBeEmpty();
        emails
            .Where(email =>
                Services.GetService(typeof(IEmailTemplate<>).MakeGenericType(email)) is null
            )
            .Select(email => email.Name)
            .ShouldBeEmpty("Register an IEmailTemplate<T> for each email");
    }

    [Fact]
    public void EveryTemplateParsesAndNoneWritesRawValues()
    {
        var assembly = typeof(EmailSender).Assembly;
        var templates = assembly
            .GetManifestResourceNames()
            .Where(name => name.EndsWith(".liquid", StringComparison.Ordinal))
            .ToList();

        templates.ShouldNotBeEmpty();
        var parser = new FluidParser();
        foreach (var name in templates)
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            var source = reader.ReadToEnd();
            parser.TryParse(source, out _, out var error).ShouldBeTrue($"{name}: {error}");
            // Encoding is the renderer's job: raw would let user input write markup.
            RawOutput().IsMatch(source).ShouldBeFalse($"{name} uses raw");
        }
    }

    [GeneratedRegex(@"\|\s*raw\b|\{%-?\s*raw\b")]
    private static partial Regex RawOutput();
}
