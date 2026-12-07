using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointmentSystem.Data;

/// <summary>
/// ASP.NET Identity store (users, roles, password hashes). It only holds accounts:
/// specialties, doctors, slots and appointments belong to the WebAPI's database.
/// It can share the same SQL database as the API: it uses its own migrations history table.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<IdentityUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }
}
