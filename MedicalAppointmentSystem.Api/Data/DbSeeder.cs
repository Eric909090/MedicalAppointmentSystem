using MedicalAppointmentSystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointmentSystem.Api.Data;

/// <summary>Demo data: 4 specialties, sample doctors (Dr. Patel, Dr. Tremblay...), 30-minute slots.
/// Patient/admin accounts live in the MVC app's ASP.NET Identity store, not here.</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db, TimeProvider time)
    {
        if (await db.Specialties.AnyAsync()) return;

        var gp = new Specialty { Name = "General Practice" };
        var derm = new Specialty { Name = "Dermatology" };
        var physio = new Specialty { Name = "Physiotherapy" };
        var dental = new Specialty { Name = "Dental Checkup" };
        db.Specialties.AddRange(gp, derm, physio, dental);

        var doctors = new[]
        {
            new Doctor { FullName = "Dr. Patel", Specialty = gp },
            new Doctor { FullName = "Dr. Tremblay", Specialty = derm },
            new Doctor { FullName = "Dr. Nguyen", Specialty = physio },
            new Doctor { FullName = "Dr. Roy", Specialty = dental },
        };
        db.Doctors.AddRange(doctors);

        // Next 10 weekdays, 09:00-12:00 and 13:00-16:00 (UTC), 30-minute slots.
        var day = time.GetUtcNow().UtcDateTime.Date.AddDays(1);
        for (var added = 0; added < 10; day = day.AddDays(1))
        {
            if (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            added++;
            foreach (var doctor in doctors)
            {
                foreach (var startHour in new[] { 9.0, 9.5, 10, 10.5, 11, 11.5, 13, 13.5, 14, 14.5, 15, 15.5 })
                {
                    var start = DateTime.SpecifyKind(day.AddHours(startHour), DateTimeKind.Utc);
                    db.Slots.Add(new Slot { Doctor = doctor, Start = start, End = start.AddMinutes(30) });
                }
            }
        }
        await db.SaveChangesAsync();
    }
}
