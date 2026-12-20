namespace Cartly.Infrastructure.Email;

/// <summary>An email rendered from its Liquid files: its subject and both bodies.</summary>
public sealed record RenderedEmail(string Subject, string Html, string Text);
