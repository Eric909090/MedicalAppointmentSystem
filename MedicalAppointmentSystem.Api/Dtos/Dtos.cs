using System.ComponentModel.DataAnnotations;

namespace MedicalAppointmentSystem.Api.Dtos;

public record SpecialtyDto(int Id, string Name);
public record DoctorDto(int Id, string FullName, int SpecialtyId, string Specialty);
public record SlotDto(int Id, int DoctorId, string DoctorName, int SpecialtyId, string Specialty, DateTime Start, DateTime End);

public record AppointmentDto(
    int Id, int SlotId, int DoctorId, string DoctorName, string Specialty,
    DateTime Start, DateTime End, string Status, string PatientId);

public record BookAppointmentRequest([Range(1, int.MaxValue)] int SlotId);

public record SpecialtyRequest([Required, StringLength(100, MinimumLength = 2)] string Name);

public record DoctorRequest(
    [Required, StringLength(150, MinimumLength = 2)] string FullName,
    [Range(1, int.MaxValue)] int SpecialtyId);

/// <summary>Start is UTC. The slot length is fixed (30 min) unless DurationMinutes is given.</summary>
public record SlotRequest(
    [Range(1, int.MaxValue)] int DoctorId,
    DateTime Start,
    [Range(5, 240)] int DurationMinutes = 30);

public record DevTokenRequest([Required] string UserId, [Required] string Role);
