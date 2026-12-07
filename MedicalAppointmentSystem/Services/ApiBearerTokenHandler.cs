using System.Net.Http.Headers;
using System.Security.Claims;
using MedicalAppointmentSystem.Data;

namespace MedicalAppointmentSystem.Services;

/// <summary>
/// Adds "Authorization: Bearer &lt;jwt&gt;" to every call the MVC app makes to the WebAPI,
/// built from the signed-in user's Identity id and role.
/// </summary>
public class ApiBearerTokenHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _http;
    private readonly JwtTokenService _tokens;

    public ApiBearerTokenHandler(IHttpContextAccessor http, JwtTokenService tokens)
    {
        _http = http;
        _tokens = tokens;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var user = _http.HttpContext?.User;
        var userId = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user?.Identity?.IsAuthenticated == true && userId is not null)
        {
            var role = user.IsInRole(AppRoles.Admin) ? AppRoles.Admin : AppRoles.Patient;
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _tokens.CreateToken(userId, role));
        }
        return base.SendAsync(request, ct);
    }
}
