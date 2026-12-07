using System.ComponentModel.DataAnnotations;
using MedicalAppointmentSystem.Models.Api;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedicalAppointmentSystem.Models.ViewModels;

public class AdminAppointmentsViewModel
{
    public int? DoctorId { get; set; }
    public DateOnly? Date { get; set; }
    public string? Status { get; set; }
    public List<SelectListItem> Doctors { get; set; } = new();
    public List<AppointmentDto> Appointments { get; set; } = new();
    /// <summary>Identity user id → e-mail, so admins see who booked instead of a GUID.</summary>
    public Dictionary<string, string> PatientEmails { get; set; } = new();

    public string PatientLabel(string patientId) =>
        PatientEmails.TryGetValue(patientId, out var email) ? email : patientId;
}

public class SpecialtyFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(100, MinimumLength = 2), Display(Name = "Service name")]
    public string Name { get; set; } = "";
}

public class SpecialtiesViewModel
{
    public List<SpecialtyDto> Specialties { get; set; } = new();
    public SpecialtyFormViewModel NewSpecialty { get; set; } = new();
}

public class DoctorFormViewModel
{
    [Required, StringLength(150, MinimumLength = 2), Display(Name = "Full name")]
    public string FullName { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Choose a specialty."), Display(Name = "Specialty")]
    public int SpecialtyId { get; set; }
}

public class DoctorsViewModel
{
    public List<DoctorDto> Doctors { get; set; } = new();
    public List<SelectListItem> Specialties { get; set; } = new();
    public DoctorFormViewModel NewDoctor { get; set; } = new();
}

public class SlotFormViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Choose a practitioner."), Display(Name = "Practitioner")]
    public int DoctorId { get; set; }

    [Required, DataType(DataType.Date), Display(Name = "Date (UTC)")]
    public DateOnly? Date { get; set; }

    [Required, DataType(DataType.Time), Display(Name = "Start time (UTC)")]
    public TimeOnly? StartTime { get; set; }

    [Range(5, 240), Display(Name = "Duration (minutes)")]
    public int DurationMinutes { get; set; } = 30;
}

public class AdminSlotsViewModel
{
    public int? SpecialtyId { get; set; }
    public DateOnly? Date { get; set; }
    public List<SelectListItem> Specialties { get; set; } = new();
    public List<SelectListItem> Doctors { get; set; } = new();
    public List<SlotDto> Slots { get; set; } = new();
    public SlotFormViewModel NewSlot { get; set; } = new();
}
