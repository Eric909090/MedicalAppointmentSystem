using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using MedicalAppointmentSystem.Api.Data;
using MedicalAppointmentSystem.Api.Dtos;
using MedicalAppointmentSystem.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace MedicalAppointmentSystem.Tests;

/// <summary>End-to-end through the real pipeline: JWT validation, [Authorize] roles, controllers, EF/SQLite.</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    public const string Key = "test-key-test-key-test-key-test-key-1234";
    private readonly SqliteConnection _conn = new("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _conn.Open();
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", Key);
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.ConfigureServices(services =>
        {
            // swap SQL Server for in-memory SQLite (EF Core 9+ also keeps an options-configuration descriptor)
            foreach (var d in services.Where(d =>
                d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                d.ServiceType.Name.StartsWith("IDbContextOptionsConfiguration")).ToList())
                services.Remove(d);
            services.AddDbContext<AppDbContext>(o => o.UseSqlite(_conn));
        });
    }

    public string Token(string userId, string role)
    {
        using var scope = Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<JwtTokenService>().CreateToken(userId, role);
    }

    public HttpClient ClientFor(string? userId, string? role)
    {
        var c = CreateClient();
        if (userId is not null)
            c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(userId, role!));
        return c;
    }

    public int SeedOneFutureSlot()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.EnsureCreated();
        var doc = new Api.Models.Doctor { FullName = "Dr. Patel", Specialty = new Api.Models.Specialty { Name = "GP-" + Guid.NewGuid() } };
        var start = DateTime.UtcNow.AddDays(2);
        var slot = new Api.Models.Slot { Doctor = doc, Start = start, End = start.AddMinutes(30) };
        db.Slots.Add(slot);
        db.SaveChanges();
        return slot.Id;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _conn.Dispose();
    }
}

public class ApiAuthTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _f;
    public ApiAuthTests(ApiFactory f) => _f = f;

    [Fact]
    public async Task Slots_WithoutToken_Returns401()
    {
        var r = await _f.ClientFor(null, null).GetAsync("/api/slots");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Slots_WithTokenSignedByWrongKey_Returns401()
    {
        var bad = new JwtTokenService(Options.Create(new JwtSettings { Key = "another-key-another-key-another-key-99" }), TimeProvider.System)
            .CreateToken("u1", "Patient");
        var c = _f.CreateClient();
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bad);

        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/slots")).StatusCode);
    }

    [Fact]
    public async Task Patient_BooksSlot_Returns201_ThenSecondPatientGets409()
    {
        var slotId = _f.SeedOneFutureSlot();

        var first = await _f.ClientFor("patient-1", "Patient").PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slotId));
        var second = await _f.ClientFor("patient-2", "Patient").PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slotId));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task AdminEndpoints_PatientGets403_AdminGets200()
    {
        _f.SeedOneFutureSlot();

        var asPatient = await _f.ClientFor("patient-1", "Patient").GetAsync("/api/admin/appointments");
        var asAdmin = await _f.ClientFor("admin-1", "Admin").GetAsync("/api/admin/appointments");

        Assert.Equal(HttpStatusCode.Forbidden, asPatient.StatusCode);
        Assert.Equal(HttpStatusCode.OK, asAdmin.StatusCode);
    }

    [Fact]
    public async Task Admin_CannotBookAppointments_OnlyPatientsCan()
    {
        var slotId = _f.SeedOneFutureSlot();
        var r = await _f.ClientFor("admin-1", "Admin").PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(slotId));
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }
}

public class ApiValidationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _f;
    public ApiValidationTests(ApiFactory f) => _f = f;

    [Fact]
    public async Task Book_WithInvalidSlotId_Returns400()
    {
        var r = await _f.ClientFor("patient-1", "Patient").PostAsJsonAsync("/api/appointments", new BookAppointmentRequest(0));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }
}
