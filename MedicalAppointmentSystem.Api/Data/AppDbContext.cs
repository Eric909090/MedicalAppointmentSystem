using MedicalAppointmentSystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointmentSystem.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Specialty> Specialties => Set<Specialty>();
    public DbSet<Doctor> Doctors => Set<Doctor>();
    public DbSet<Slot> Slots => Set<Slot>();
    public DbSet<Appointment> Appointments => Set<Appointment>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Always hand back UTC DateTimes (SQL Server/SQLite return Kind=Unspecified).
        builder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Specialty>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<Doctor>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.HasOne(x => x.Specialty).WithMany(s => s.Doctors)
                .HasForeignKey(x => x.SpecialtyId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Slot>(e =>
        {
            e.HasOne(x => x.Doctor).WithMany()
                .HasForeignKey(x => x.DoctorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.DoctorId, x.Start }).IsUnique();
        });

        b.Entity<Appointment>(e =>
        {
            e.Property(x => x.PatientId).HasMaxLength(450).IsRequired();
            e.Property(x => x.CancelledBy).HasMaxLength(450);
            e.HasOne(x => x.Slot).WithMany()
                .HasForeignKey(x => x.SlotId).OnDelete(DeleteBehavior.Restrict);

            // SAFETY NET for conflict detection: even if two requests pass the
            // BookingService checks at the same instant, the database refuses a
            // second *active* booking for the same doctor + start time.
            // Filtered so a cancelled appointment does not block a re-booking.
            e.HasIndex(x => new { x.DoctorId, x.Start })
                .IsUnique()
                .HasFilter("[Status] = 0");

            e.HasIndex(x => new { x.PatientId, x.Status });
        });
    }
}

public class UtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter()
        : base(v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
               v => DateTime.SpecifyKind(v, DateTimeKind.Utc)) { }
}
