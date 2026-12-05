using MedicalAppointmentSystem.Api.Data;
using MedicalAppointmentSystem.Api.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointmentSystem.Tests;

public class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _now;
    public FakeTimeProvider(DateTimeOffset now) => _now = now;
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>A real relational database (SQLite in memory) so the unique indexes really fire.</summary>
public sealed class TestDb : IDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private readonly SqliteConnection _connection;
    public FakeTimeProvider Time { get; } = new(Now);

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        using var db = NewContext();
        db.Database.EnsureCreated();
    }

    public AppDbContext NewContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    /// <summary>Doctor with one 30-min slot starting <paramref name="hoursFromNow"/> hours from now.</summary>
    public (Doctor doctor, Slot slot) AddDoctorWithSlot(int hoursFromNow = 24, string name = "Dr. Patel", string specialty = "General Practice")
    {
        using var db = NewContext();
        var sp = db.Specialties.FirstOrDefault(s => s.Name == specialty) ?? new Specialty { Name = specialty };
        var doctor = new Doctor { FullName = name, Specialty = sp };
        var start = Now.UtcDateTime.AddHours(hoursFromNow);
        var slot = new Slot { Doctor = doctor, Start = start, End = start.AddMinutes(30) };
        db.Slots.Add(slot);
        db.SaveChanges();
        return (doctor, slot);
    }

    public Slot AddSlot(int doctorId, DateTime start, int minutes = 30)
    {
        using var db = NewContext();
        var slot = new Slot { DoctorId = doctorId, Start = start, End = start.AddMinutes(minutes) };
        db.Slots.Add(slot);
        db.SaveChanges();
        return slot;
    }

    public void Dispose() => _connection.Dispose();
}
