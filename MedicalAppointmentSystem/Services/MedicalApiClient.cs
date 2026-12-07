using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MedicalAppointmentSystem.Models.Api;

namespace MedicalAppointmentSystem.Services;

/// <summary>Typed HttpClient for the WebAPI. The JWT is attached by <see cref="ApiBearerTokenHandler"/>.</summary>
public class MedicalApiClient
{
    private readonly HttpClient _http;
    private readonly ILogger<MedicalApiClient> _logger;

    public MedicalApiClient(HttpClient http, ILogger<MedicalApiClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    // ---------- patient / any signed-in user ----------
    public Task<ApiResult<List<SpecialtyDto>>> GetSpecialtiesAsync(CancellationToken ct = default) =>
        GetAsync<List<SpecialtyDto>>("api/specialties", ct);

    public Task<ApiResult<List<SlotDto>>> GetAvailableSlotsAsync(int? specialtyId, DateOnly? date, CancellationToken ct = default) =>
        GetAsync<List<SlotDto>>("api/slots" + Query(("specialtyId", specialtyId?.ToString()), ("date", Format(date))), ct);

    public Task<ApiResult<AppointmentDto>> BookAsync(int slotId, CancellationToken ct = default) =>
        SendAsync<AppointmentDto>(HttpMethod.Post, "api/appointments", new { slotId }, ct);

    public Task<ApiResult<List<AppointmentDto>>> GetMyAppointmentsAsync(CancellationToken ct = default) =>
        GetAsync<List<AppointmentDto>>("api/appointments/mine", ct);

    public Task<ApiResult> CancelAppointmentAsync(int id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"api/appointments/{id}", null, ct);

    // ---------- admin ----------
    public Task<ApiResult<List<AppointmentDto>>> GetAllAppointmentsAsync(int? doctorId, DateOnly? date, string? status, CancellationToken ct = default) =>
        GetAsync<List<AppointmentDto>>("api/admin/appointments" +
            Query(("doctorId", doctorId?.ToString()), ("date", Format(date)), ("status", status)), ct);

    public Task<ApiResult<SpecialtyDto>> CreateSpecialtyAsync(string name, CancellationToken ct = default) =>
        SendAsync<SpecialtyDto>(HttpMethod.Post, "api/admin/specialties", new { name }, ct);

    public Task<ApiResult<SpecialtyDto>> UpdateSpecialtyAsync(int id, string name, CancellationToken ct = default) =>
        SendAsync<SpecialtyDto>(HttpMethod.Put, $"api/admin/specialties/{id}", new { name }, ct);

    public Task<ApiResult> DeleteSpecialtyAsync(int id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"api/admin/specialties/{id}", null, ct);

    public Task<ApiResult<List<DoctorDto>>> GetDoctorsAsync(CancellationToken ct = default) =>
        GetAsync<List<DoctorDto>>("api/admin/doctors", ct);

    public Task<ApiResult<DoctorDto>> CreateDoctorAsync(string fullName, int specialtyId, CancellationToken ct = default) =>
        SendAsync<DoctorDto>(HttpMethod.Post, "api/admin/doctors", new { fullName, specialtyId }, ct);

    public Task<ApiResult<SlotDto>> CreateSlotAsync(int doctorId, DateTime startUtc, int durationMinutes, CancellationToken ct = default) =>
        SendAsync<SlotDto>(HttpMethod.Post, "api/admin/slots",
            new { doctorId, start = DateTime.SpecifyKind(startUtc, DateTimeKind.Utc), durationMinutes }, ct);

    public Task<ApiResult> DeleteSlotAsync(int id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, $"api/admin/slots/{id}", null, ct);

    // ---------- plumbing ----------
    private static string? Format(DateOnly? d) => d?.ToString("yyyy-MM-dd");

    private static string Query(params (string Key, string? Value)[] parts)
    {
        var q = string.Join("&", parts.Where(p => !string.IsNullOrEmpty(p.Value))
                                       .Select(p => $"{p.Key}={Uri.EscapeDataString(p.Value!)}"));
        return q.Length == 0 ? "" : "?" + q;
    }

    private async Task<ApiResult<T>> GetAsync<T>(string url, CancellationToken ct)
    {
        try
        {
            using var response = await _http.GetAsync(url, ct);
            return await ReadAsync<T>(response, ct);
        }
        catch (HttpRequestException ex)
        {
            return Unreachable<T>(ex);
        }
    }

    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string url, object? body, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url) { Content = body is null ? null : JsonContent.Create(body) };
            using var response = await _http.SendAsync(request, ct);
            return await ReadAsync<T>(response, ct);
        }
        catch (HttpRequestException ex)
        {
            return Unreachable<T>(ex);
        }
    }

    private async Task<ApiResult> SendAsync(HttpMethod method, string url, object? body, CancellationToken ct)
    {
        var r = await SendAsync<object>(method, url, body, ct);
        return new ApiResult { Succeeded = r.Succeeded, StatusCode = r.StatusCode, Error = r.Error };
    }

    private static async Task<ApiResult<T>> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        var status = (int)response.StatusCode;
        if (response.IsSuccessStatusCode)
        {
            T? value = default;
            if (response.StatusCode != HttpStatusCode.NoContent && response.Content.Headers.ContentLength != 0)
                value = await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
            return new ApiResult<T> { Succeeded = true, StatusCode = status, Value = value };
        }
        return new ApiResult<T> { Succeeded = false, StatusCode = status, Error = await ErrorMessageAsync(response, ct) };
    }

    /// <summary>Turns ProblemDetails / validation errors from the API into one readable sentence.</summary>
    private static async Task<string> ErrorMessageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        string? fromBody = null;
        try
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            if (!string.IsNullOrWhiteSpace(body))
            {
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                    fromBody = string.Join(" ", errors.EnumerateObject()
                        .SelectMany(e => e.Value.EnumerateArray().Select(v => v.GetString())));
                else if (root.TryGetProperty("title", out var title))
                    fromBody = title.GetString();
                else if (root.TryGetProperty("error", out var error))
                    fromBody = error.GetString();
            }
        }
        catch (JsonException) { /* not JSON: fall back to the status text below */ }

        if (!string.IsNullOrWhiteSpace(fromBody)) return fromBody!;
        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Your session could not be verified by the server. Please sign in again.",
            HttpStatusCode.Forbidden => "You are not allowed to do that.",
            HttpStatusCode.NotFound => "That item no longer exists.",
            HttpStatusCode.Conflict => "That conflicts with an existing booking.",
            _ => $"The server returned an error ({(int)response.StatusCode})."
        };
    }

    private ApiResult<T> Unreachable<T>(HttpRequestException ex)
    {
        _logger.LogError(ex, "WebAPI unreachable at {BaseAddress}", _http.BaseAddress);
        return new ApiResult<T>
        {
            Succeeded = false,
            StatusCode = 503,
            Error = "The appointment service is not reachable right now. Please try again in a moment."
        };
    }
}
