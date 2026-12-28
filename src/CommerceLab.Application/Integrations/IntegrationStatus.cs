namespace CommerceLab.Application.Integrations;

/// <summary>Which implementation is behind a capability. Never holds keys or connection strings.</summary>
/// <param name="IsLive">False when a local stand-in is used.</param>
public sealed record IntegrationStatus(string Capability, string Provider, bool IsLive);
