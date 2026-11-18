using System;
namespace BusinessForge.ControlApi.Auth.Configuration;

/// <summary>
/// Options for JWT authentication. Values are bound from configuration (appsettings.json) and/or environment variables.
/// </summary>
public class JwtOptions
{
    /// <summary>
    /// Secret key used for signing JWT tokens. Must be provided via environment variable "JWT_SECRET" or configuration.
    /// </summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>
    /// Token lifetime. Default is 1 hour.
    /// </summary>
    public TimeSpan TokenLifetime { get; set; } = TimeSpan.FromHours(1);
}

/// <summary>
/// Higher‑level identity options grouping JWT settings.
/// </summary>
public class IdentityOptions
{
    public JwtOptions Jwt { get; set; } = new();
}
