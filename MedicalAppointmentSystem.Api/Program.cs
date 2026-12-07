using System.Text;
using MedicalAppointmentSystem.Api.Data;
using MedicalAppointmentSystem.Api.Dtos;
using MedicalAppointmentSystem.Api.Models;
using MedicalAppointmentSystem.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// ---- configuration (secrets come from user-secrets locally / Azure Key Vault in the cloud) ----
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton(TimeProvider.System);

// ---- database: SQL Server locally, Azure SQL later (same provider, different connection string) ----
builder.Services.AddDbContext<AppDbContext>((sp, o) =>
    o.UseSqlServer(sp.GetRequiredService<IConfiguration>().GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddSingleton<JwtTokenService>();

// ---- JWT validation: signature, issuer, audience, expiry, role claim ----
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtSettings>>((o, settings) =>
    {
        var jwt = settings.Value;
        if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 32)
            throw new InvalidOperationException(
                "Jwt:Key is missing or shorter than 32 characters. Set it with user-secrets or Key Vault.");

        o.MapInboundClaims = false; // keep "sub" and "role" as they are in the token
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = jwt.Issuer,
            ValidateAudience = true, ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddControllers();

var app = builder.Build();

// Apply migrations + seed demo data when asked (Development: on by default; Azure: Eric flips it on once).
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    if (app.Configuration.GetValue<bool>("Database:Seed"))
        await DbSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<TimeProvider>());
}

if (app.Environment.IsDevelopment())
{
    // Postman helper so the API can be tested before the MVC login exists. Never mapped outside Development.
    app.MapPost("/api/dev/token", (DevTokenRequest req, JwtTokenService tokens) =>
        req.Role is Roles.Patient or Roles.Admin
            ? Results.Ok(new { token = tokens.CreateToken(req.UserId, req.Role) })
            : Results.BadRequest(new { error = "Role must be Patient or Admin." }));
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program { }
