namespace Cartly.GatewayTests;

/// <summary>What the stand-in API received: the path and query it was sent, and its headers.</summary>
public sealed record UpstreamEcho(string Path, string Query, Dictionary<string, string> Headers);
