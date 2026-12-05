using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MedicalAppointmentSystem.Api.Services;

public class JwtSettings
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "MedicalAppointmentSystem.Mvc";
    public string Audience { get; set; } = "MedicalAppointmentSystem.Api";
    public int ExpiryMinutes { get; set; } = 60;
}

/// <summary>
/// Token contract shared with the MVC app: claims "sub" (user id) and "role" (Patient | Admin),
/// signed HS256 with Jwt:Key, same Issuer/Audience on both sides.
/// The MVC app mints tokens like this after ASP.NET Identity login; the API only validates them
/// (this class is also used by the Development-only /api/dev/token endpoint for Postman).
/// </summary>
public class JwtTokenService
{
    private readonly JwtSettings _s;
    private readonly TimeProvider _time;

    public JwtTokenService(IOptions<JwtSettings> options, TimeProvider time)
    {
        _s = options.Value;
        _time = time;
    }

    public string CreateToken(string userId, string role)
    {
        var creds = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_s.Key)), SecurityAlgorithms.HmacSha256);
        var now = _time.GetUtcNow().UtcDateTime;
        var token = new JwtSecurityToken(
            _s.Issuer, _s.Audience,
            new[]
            {
                new System.Security.Claims.Claim(JwtRegisteredClaimNames.Sub, userId),
                new System.Security.Claims.Claim("role", role)
            },
            notBefore: now, expires: now.AddMinutes(_s.ExpiryMinutes), signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
