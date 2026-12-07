namespace MedicalAppointmentSystem.Api.Models;

public static class Roles
{
    public const string Patient = "Patient";
    public const string Admin = "Admin";
}

/// <summary>A clinical service / medical specialty (General Practice, Dermatology...).</summary>
public class Specialty
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<Doctor> Doctors { get; set; } = new();
}

public class Doctor
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public int SpecialtyId { get; set; }
    public Specialty? Specialty { get; set; }
}

/// <summary>A bookable block of time for one doctor. All times are UTC.</summary>
public class Slot
{
    public int Id { get; set; }
    public int DoctorId { get; set; }
    public Doctor? Doctor { get; set; }
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
}

public enum AppointmentStatus
{
    Booked = 0,
    Cancelled = 1
}

public class Appointment
{
    public int Id { get; set; }
    public int SlotId { get; set; }
    public Slot? Slot { get; set; }

    // Denormalised from the slot so the database can enforce
    // "one active appointment per doctor per start time" with a unique index.
    public int DoctorId { get; set; }
    public DateTime Start { get; set; }
    public DateTime End { get; set; }

    /// <summary>Identity user id (the "sub" claim of the JWT).</summary>
    public string PatientId { get; set; } = "";
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Booked;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public string? CancelledBy { get; set; }
}
