namespace MedicalAppointmentSystem.Models.Api;

// Mirrors of the WebAPI DTOs (MedicalAppointmentSystem.Api/Dtos/Dtos.cs). All times are UTC.

public record SpecialtyDto(int Id, string Name);

public record DoctorDto(int Id, string FullName, int SpecialtyId, string Specialty);

public record SlotDto(int Id, int DoctorId, string DoctorName, int SpecialtyId, string Specialty, DateTime Start, DateTime End);

public record AppointmentDto(
    int Id, int SlotId, int DoctorId, string DoctorName, string Specialty,
    DateTime Start, DateTime End, string Status, string PatientId)
{
    public bool IsBooked => Status == "Booked";
}

/// <summary>Outcome of an API call: the value on success, otherwise the HTTP status and a readable message.</summary>
public class ApiResult
{
    public bool Succeeded { get; init; }
    public int StatusCode { get; init; }
    public string? Error { get; init; }
}

public class ApiResult<T> : ApiResult
{
    public T? Value { get; init; }
}
