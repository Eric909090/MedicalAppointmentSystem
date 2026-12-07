using MedicalAppointmentSystem.Data;
using MedicalAppointmentSystem.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---- ASP.NET Identity (users, roles, login cookie). Secrets come from user-secrets locally / Key Vault in Azure. ----
builder.Services.AddDbContext<ApplicationDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.MigrationsHistoryTable("__IdentityMigrationsHistory"))); // can share the API's database safely

builder.Services.AddIdentity<IdentityUser, IdentityRole>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 6;
        o.Password.RequireNonAlphanumeric = false;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = ".MedicalAppointmentSystem.Auth";
    // HTTPS-only cookie (DevOps setting); Development also allows the plain-http launch profile.
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.LoginPath = "/Account/Login";
    o.LogoutPath = "/Account/Logout";
    o.AccessDeniedPath = "/Account/AccessDenied";
    o.SlidingExpiration = true;
});

// ---- Optional "Sign in with Google" (DevOps setup): only enabled when Authentication:Google:ClientId/ClientSecret
// are set (user-secrets / Key Vault). Google users get a normal Identity account with the Patient role. ----
var google = builder.Configuration.GetSection("Authentication:Google");
if (!string.IsNullOrWhiteSpace(google["ClientId"]) && !string.IsNullOrWhiteSpace(google["ClientSecret"]))
{
    builder.Services.AddAuthentication().AddGoogle(o =>
    {
        o.ClientId = google["ClientId"]!;
        o.ClientSecret = google["ClientSecret"]!;
        o.AccessDeniedPath = "/Account/Login";
    });
}

// ---- JWT minted server-side and sent to the WebAPI on every call (never exposed to the browser) ----
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<ApiBearerTokenHandler>();
builder.Services.AddHttpClient<MedicalApiClient>(c =>
    {
        var baseUrl = builder.Configuration["Api:BaseUrl"];
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("Api:BaseUrl is not configured (the WebAPI's address).");
        c.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
        c.Timeout = TimeSpan.FromSeconds(15);
    })
    .AddHttpMessageHandler<ApiBearerTokenHandler>();

builder.Services.AddControllersWithViews();

var app = builder.Build();

// Fail fast on a missing/short Jwt:Key instead of on the first API call.
app.Services.GetRequiredService<JwtTokenService>();

// Roles always; migrations + demo accounts when enabled (Development: on; Azure: flip on once).
await IdentitySeeder.SeedAsync(app.Services, app.Configuration,
    migrate: app.Configuration.GetValue<bool>("Database:MigrateOnStartup"),
    seedUsers: app.Configuration.GetValue<bool>("Database:Seed"));

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Appointments}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
