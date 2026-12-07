using MedicalAppointmentSystem.Api.Dtos;
using MedicalAppointmentSystem.Api.Models;
using MedicalAppointmentSystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MedicalAppointmentSystem.Api.Controllers;

[ApiController, Authorize(Roles = Roles.Admin), Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly IAdminService _admin;
    public AdminController(IAdminService admin) => _admin = admin;

    [HttpGet("appointments")]
    public async Task<ActionResult<List<AppointmentDto>>> Appointments(
        int? doctorId, DateOnly? date, AppointmentStatus? status, CancellationToken ct) =>
        await _admin.GetAllAppointmentsAsync(doctorId, date, status, ct);

    // ---- clinical services (specialties) ----
    [HttpPost("specialties")]
    public async Task<ActionResult<SpecialtyDto>> CreateSpecialty(SpecialtyRequest req, CancellationToken ct)
    {
        var r = await _admin.CreateSpecialtyAsync(req.Name, ct);
        return r.Succeeded ? Created($"/api/specialties", r.Value) : this.ToProblem(r);
    }

    [HttpPut("specialties/{id:int}")]
    public async Task<ActionResult<SpecialtyDto>> UpdateSpecialty(int id, SpecialtyRequest req, CancellationToken ct)
    {
        var r = await _admin.UpdateSpecialtyAsync(id, req.Name, ct);
        return r.Succeeded ? r.Value! : this.ToProblem(r);
    }

    [HttpDelete("specialties/{id:int}")]
    public async Task<IActionResult> DeleteSpecialty(int id, CancellationToken ct)
    {
        var r = await _admin.DeleteSpecialtyAsync(id, ct);
        return r.Succeeded ? NoContent() : this.ToProblem(r);
    }

    // ---- doctors ----
    [HttpGet("doctors")]
    public async Task<ActionResult<List<DoctorDto>>> Doctors(CancellationToken ct) =>
        await _admin.GetDoctorsAsync(ct);

    [HttpPost("doctors")]
    public async Task<ActionResult<DoctorDto>> CreateDoctor(DoctorRequest req, CancellationToken ct)
    {
        var r = await _admin.CreateDoctorAsync(req.FullName, req.SpecialtyId, ct);
        return r.Succeeded ? Created("/api/admin/doctors", r.Value) : this.ToProblem(r);
    }

    // ---- practitioner availability slots ----
    [HttpPost("slots")]
    public async Task<ActionResult<SlotDto>> CreateSlot(SlotRequest req, CancellationToken ct)
    {
        var r = await _admin.CreateSlotAsync(req.DoctorId, req.Start, req.DurationMinutes, ct);
        return r.Succeeded ? Created("/api/slots", r.Value) : this.ToProblem(r);
    }

    [HttpDelete("slots/{id:int}")]
    public async Task<IActionResult> DeleteSlot(int id, CancellationToken ct)
    {
        var r = await _admin.DeleteSlotAsync(id, ct);
        return r.Succeeded ? NoContent() : this.ToProblem(r);
    }
}
