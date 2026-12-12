using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Fluid;
using Fluid.Values;
using Microsoft.Extensions.FileProviders;

namespace Cartly.Infrastructure.Email;

/// <summary>
/// Renders an email from its Liquid files with Fluid (ADR 040): <c>Templates/{name}/</c> holds its
/// <c>Subject.liquid</c>, <c>Text.liquid</c> and <c>Html.liquid</c>, and the HTML goes inside
/// <c>Templates/Shared/Layout.liquid</c>. The templates are embedded in this assembly. Encoding is
/// decided here, never in a template: the HTML encodes every value, the subject and text encode
/// none, and the body enters the layout already rendered, so no template uses <c>raw</c>.
/// </summary>
public sealed class LiquidEmailRenderer
{
    private const string TemplatesNamespace = "Cartly.Infrastructure.Email.Templates";

    private static readonly FluidParser Parser = new();

    // Encodes markup characters but keeps letters such as "ç" readable, which HtmlEncoder.Default
    // would write as numeric entities.
    private static readonly HtmlEncoder HtmlEncoder = HtmlEncoder.Create(UnicodeRanges.All);

    private readonly EmbeddedFileProvider _files = new(
        typeof(LiquidEmailRenderer).Assembly,
        TemplatesNamespace
    );
    private readonly TemplateOptions _options;
    private readonly ConcurrentDictionary<string, IFluidTemplate> _templates = new();

    public LiquidEmailRenderer() =>
        _options = new TemplateOptionsBuilder()
            .WithFileProvider(new FileProviderTemplateFileProvider(_files))
            // A misspelled variable or filter fails the send instead of leaving a blank.
            .WithStrictVariables()
            .WithStrictFilters()
            .Build();

    /// <summary>
    /// Renders the email in <c>Templates/{name}/</c>. Its files read the properties of
    /// <paramref name="email"/> (<c>{{ inviterName }}</c>) and the <paramref name="values"/>
    /// (<c>{{ link }}</c>).
    /// </summary>
    public async Task<RenderedEmail> RenderAsync(
        string name,
        object email,
        IReadOnlyDictionary<string, string> values
    )
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(values);

        var subject = (
            await RenderAsync($"{name}/Subject.liquid", email, values, encoder: null)
        ).Trim();
        if (subject.Contains('\n', StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The subject of the {name} email isn't one line.");
        }
        var text = (await RenderAsync($"{name}/Text.liquid", email, values, encoder: null)).Trim();
        var body = await RenderAsync($"{name}/Html.liquid", email, values, HtmlEncoder);

        var layout = new TemplateContext(_options);
        layout.SetValue("title", subject);
        // Already rendered and encoded: written as it is.
        layout.SetValue("body", StringValue.Create(body, encode: false));
        var html = await Template("Shared/Layout.liquid").RenderAsync(layout, HtmlEncoder);

        return new RenderedEmail(subject, html, text);
    }

    private async Task<string> RenderAsync(
        string path,
        object email,
        IReadOnlyDictionary<string, string> values,
        TextEncoder? encoder
    )
    {
        var context = new TemplateContext(email, _options);
        foreach (var (key, value) in values)
        {
            context.SetValue(key, value);
        }
        var template = Template(path);
        // Without an encoder, Fluid writes values as they are: right for a subject or plain text.
        return encoder is null
            ? await template.RenderAsync(context)
            : await template.RenderAsync(context, encoder);
    }

    private IFluidTemplate Template(string path) => _templates.GetOrAdd(path, Parse);

    private IFluidTemplate Parse(string path)
    {
        var file = _files.GetFileInfo(path);
        if (!file.Exists)
        {
            throw new InvalidOperationException($"There is no email template {path}.");
        }
        using var reader = new StreamReader(file.CreateReadStream());
        try
        {
            return Parser.Parse(reader.ReadToEnd());
        }
        catch (ParseException exception)
        {
            throw new InvalidOperationException(
                $"The email template {path} doesn't parse: {exception.Message}",
                exception
            );
        }
    }
}
