using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace MedicalAppointmentSystem.Services;

public class JwtSettings
{
    public string Key { get; set; } = "";
    public string Issuer { get; set; } = "MedicalAppointmentSystem.Mvc";
    public string Audience { get; set; } = "MedicalAppointmentSystem.Api";
    public int ExpiryMinutes { get; set; } = 60;
}

/// <summary>
/// Mints the JWT the WebAPI expects (see the API's README "JWT contract"):
/// HS256 with Jwt:Key, issuer MedicalAppointmentSystem.Mvc, audience MedicalAppointmentSystem.Api,
/// claims "sub" = Identity user id and "role" = Patient | Admin.
/// The token never leaves the server: it is only added to outgoing HttpClient calls.
/// </summary>
public class JwtTokenService
{
    private readonly JwtSettings _s;
    private readonly TimeProvider _time;

    public JwtTokenService(IOptions<JwtSettings> options, TimeProvider time)
    {
        _s = options.Value;
        _time = time;
        if (string.IsNullOrWhiteSpace(_s.Key) || _s.Key.Length < 32)
            throw new InvalidOperationException(
                "Jwt:Key is missing or shorter than 32 characters. Set the same key as the API (user-secrets / Key Vault).");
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
                new Claim(JwtRegisteredClaimNames.Sub, userId),
                new Claim("role", role)
            },
            notBefore: now, expires: now.AddMinutes(_s.ExpiryMinutes), signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
