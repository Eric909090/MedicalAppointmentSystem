using MedicalAppointmentSystem.Models.ViewModels;
using MedicalAppointmentSystem.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointmentSystem.Areas.Admin.Controllers;

/// <summary>Facility-wide bookings: filter by practitioner, date and status; cancel any booking.</summary>
public class AppointmentsController : AdminControllerBase
{
    private readonly MedicalApiClient _api;
    private readonly UserManager<IdentityUser> _users;

    public AppointmentsController(MedicalApiClient api, UserManager<IdentityUser> users)
    {
        _api = api;
        _users = users;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? doctorId, DateOnly? date, string? status, CancellationToken ct)
    {
        if (status is not ("Booked" or "Cancelled")) status = null;
        var model = new AdminAppointmentsViewModel { DoctorId = doctorId, Date = date, Status = status };

        var doctors = await _api.GetDoctorsAsync(ct);
        if (doctors.Succeeded)
            model.Doctors = doctors.Value!.OrderBy(d => d.FullName)
                .Select(d => new SelectListItem($"{d.FullName} ({d.Specialty})", d.Id.ToString(), d.Id == doctorId)).ToList();

        var result = await _api.GetAllAppointmentsAsync(doctorId, date, status, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return View(model);
        }

        model.Appointments = result.Value!;
        var ids = model.Appointments.Select(a => a.PatientId).Distinct().ToList();
        model.PatientEmails = await _users.Users.Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Email ?? u.UserName ?? u.Id, ct);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, int? doctorId, DateOnly? date, string? status, CancellationToken ct)
    {
        Flash(await _api.CancelAppointmentAsync(id, ct), $"Appointment #{id} was cancelled.", "Could not cancel the appointment");
        return RedirectToAction(nameof(Index), new { doctorId, date = date?.ToString("yyyy-MM-dd"), status });
    }
}
