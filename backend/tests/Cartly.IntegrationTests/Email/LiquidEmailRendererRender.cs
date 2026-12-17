using System.Text.RegularExpressions;
using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Interfaces;
using Cartly.Infrastructure.Email;
using Cartly.Infrastructure.Email.Templates;
using Cartly.Infrastructure.Email.Templates.EmailConfirmation;
using Cartly.Infrastructure.Email.Templates.PasswordReset;
using Cartly.IntegrationTests.Data;
using Cartly.UseCases.Interfaces;
using Fluid;

namespace Cartly.IntegrationTests.Email;

/// <summary>
/// The emails as <see cref="LiquidEmailRenderer"/> renders them from their Liquid templates: each one's
/// subject, bodies and link to the web app, with codes and tokens in the fragment only (ADR 021),
/// every value HTML-encoded in the HTML part, and a template for every email (ADR 040).
/// </summary>
public partial class LiquidEmailRendererRender(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private static readonly DateTimeOffset ExpiresAt = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private const string To = "bea@example.com";

    private Task<RenderedEmail> RenderAsync<TEmail>(TEmail email)
        where TEmail : IEmail =>
        Services.GetRequiredService<LiquidEmailRenderer>().RenderAsync(email);

    /// <summary>The one link to the web app in the plain-text part.</summary>
    private static Uri LinkIn(RenderedEmail email) =>
        new(
            email
                .Text.Split(['\n', '\r', ' '])
                .Single(word =>
                    word.StartsWith(PostgresDatabaseFixture.ClientUrl, StringComparison.Ordinal)
                )
        );

    [Fact]
    public async Task LinksToTheWebAppWithTheTokenInTheFragment()
    {
        var rendered = await RenderAsync(
            new InvitationEmail(To, "Ada", "Party", "tok_en-1", ExpiresAt)
        );

        rendered.Subject.ShouldBe("Ada shared the list \"Party\" with you");
        rendered.Text.ShouldContain("2026-12-06 12:00 UTC");
        LinkIn(rendered)
            .ToString()
            .ShouldBe($"{PostgresDatabaseFixture.ClientUrl}/invite#t=tok_en-1");
        rendered.Html.ShouldContain(
            $"href=\"{PostgresDatabaseFixture.ClientUrl}/invite#t=tok_en-1\"",
            Case.Sensitive
        );
    }

    [Fact]
    public async Task WrapsTheHtmlInTheLayoutTitledWithTheSubject()
    {
        var rendered = await RenderAsync(
            new InvitationEmail(To, "Ada", "Party", "token", ExpiresAt)
        );

        var html = rendered.Html;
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
        var rendered = await RenderAsync(
            new InvitationEmail(To, "<b>Ada</b>", "<script>alert(1)</script>", "token", ExpiresAt)
        );

        var html = rendered.Html;
        html.ShouldNotContain("<script>", Case.Insensitive);
        html.ShouldNotContain("<b>", Case.Insensitive);
        html.ShouldContain("&lt;script&gt;alert(1)&lt;/script&gt;", Case.Sensitive);
        html.ShouldContain("&lt;b&gt;Ada&lt;/b&gt;", Case.Sensitive);
    }

    [Fact]
    public async Task KeepsAccentedLettersReadableAndTheTextPartUnencoded()
    {
        var rendered = await RenderAsync(
            new InvitationEmail(To, "João", "Pão & Café", "token", ExpiresAt)
        );

        rendered.Subject.ShouldBe("João shared the list \"Pão & Café\" with you");
        rendered.Text.ShouldContain("João invited you to the shopping list \"Pão & Café\"");
        rendered.Html.ShouldContain("João invited you to the shopping list", Case.Sensitive);
        rendered.Html.ShouldContain("Pão &amp; Café", Case.Sensitive);
    }

    [Fact]
    public async Task LinksTheConfirmationToConfirmEmailWithTheUserAndCodeInTheFragment()
    {
        var rendered = await RenderAsync(new EmailConfirmationEmail(To, UserId.From(42), "c0de_-"));

        rendered.Subject.ShouldBe("Confirm your email");
        rendered.Text.ShouldStartWith("Welcome! Confirm your email address");
        LinkIn(rendered)
            .ToString()
            .ShouldBe(
                $"{PostgresDatabaseFixture.ClientUrl}/auth/confirm-email#userId=42&code=c0de_-"
            );
        rendered.Html.ShouldContain("Confirm email</a>", Case.Sensitive);
    }

    [Fact]
    public async Task LinksThePasswordResetToResetPasswordWithTheEmailAndCodeInTheFragment()
    {
        var rendered = await RenderAsync(new PasswordResetEmail(To, "c0de"));

        rendered.Subject.ShouldBe("Reset your password");
        var link = LinkIn(rendered);
        link.GetLeftPart(UriPartial.Path)
            .ShouldBe($"{PostgresDatabaseFixture.ClientUrl}/auth/reset-password");
        Uri.UnescapeDataString(link.Fragment).ShouldBe($"#email={To}&code=c0de");
        rendered.Html.ShouldContain("Choose a new password</a>", Case.Sensitive);
    }

    [Fact]
    public void EveryEmailHasARegisteredTemplate()
    {
        var emails = new[]
        {
            typeof(IEmail).Assembly,
            typeof(ICurrentUser).Assembly,
            typeof(LiquidEmailRenderer).Assembly,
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
        var assembly = typeof(LiquidEmailRenderer).Assembly;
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
