namespace TransportPlatform.Modules.IdentityAccess.Application.Models;

public sealed record AuthenticatedAccessDecision(bool Allowed, string? Code = null);
