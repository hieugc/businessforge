using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Auth.Models;
using Microsoft.IdentityModel.Tokens;

namespace BusinessForge.ControlApi.Auth.Services;

/// <summary>
/// Generates JWT tokens with claims from User entity.
/// Claims: sub=User.Id, unique_name=User.Username, workspace_id=User.WorkspaceId, role=User.Role,
/// iss="BusinessForge.ControlApi", aud="BusinessForge.ControlApi", exp=JwtOptions.TokenLifetime (default 1h).
/// </summary>
public sealed class TokenService
{
    private readonly JwtOptions _jwtOptions;

    public TokenService(JwtOptions jwtOptions)
    {
        _jwtOptions = jwtOptions ?? throw new ArgumentNullException(nameof(jwtOptions));
    }

    /// <summary>
    /// Generates a JWT token for the given user.
    /// </summary>
    public async Task<string> GenerateTokenAsync(User user, CancellationToken ct)
    {
        var expiresAt = DateTimeOffset.UtcNow + _jwtOptions.TokenLifetime;

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.UniqueName, user.UserName ?? string.Empty),
            new Claim("workspace_id", user.WorkspaceId.ToString()),
            new Claim("role", Enum.GetName(typeof(Role), user.Role)),
            new Claim(JwtRegisteredClaimNames.Iat, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString())
        };

        claims.Add(new Claim(JwtRegisteredClaimNames.Exp, expiresAt.ToUnixTimeSeconds().ToString()));

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_jwtOptions.SecretKey ?? string.Empty));

        var token = new JwtSecurityToken(
            issuer: "BusinessForge.ControlApi",
            audience: "BusinessForge.ControlApi",
            claims: claims,
            expires: expiresAt.UtcDateTime,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
