using MedicalAppointmentSystem.Data;
using MedicalAppointmentSystem.Models.ViewModels;
using MedicalAppointmentSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedicalAppointmentSystem.Controllers;

/// <summary>Browse free time slots by specialty and date, and book one (patients only).</summary>
[Authorize]
public class SlotsController : Controller
{
    private readonly MedicalApiClient _api;
    public SlotsController(MedicalApiClient api) => _api = api;

    [HttpGet]
    public async Task<IActionResult> Index(int? specialtyId, DateOnly? date, CancellationToken ct)
    {
        var model = new SlotBrowserViewModel
        {
            SpecialtyId = specialtyId,
            Date = date,
            CanBook = User.IsInRole(AppRoles.Patient)
        };

        var specialties = await _api.GetSpecialtiesAsync(ct);
        if (specialties.Succeeded)
            model.Specialties = specialties.Value!
                .Select(s => new SelectListItem(s.Name, s.Id.ToString(), s.Id == specialtyId)).ToList();
        else
            TempData["Error"] = specialties.Error;

        var slots = await _api.GetAvailableSlotsAsync(specialtyId, date, ct);
        if (slots.Succeeded) model.Slots = slots.Value!;
        else TempData["Error"] = slots.Error;

        return View(model);
    }

    [HttpPost, Authorize(Roles = AppRoles.Patient), ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(int slotId, int? specialtyId, DateOnly? date, CancellationToken ct)
    {
        var result = await _api.BookAsync(slotId, ct);
        if (result.Succeeded)
        {
            var a = result.Value!;
            TempData["Success"] = $"Booked: {a.Specialty} with {a.DoctorName} on {a.Start:ddd MMM d, yyyy 'at' HH:mm} UTC.";
            return RedirectToAction("Index", "Appointments");
        }

        TempData["Error"] = result.StatusCode == 409
            ? $"Could not book this slot: {result.Error}"
            : result.Error;
        return RedirectToAction(nameof(Index), new { specialtyId, date = date?.ToString("yyyy-MM-dd") });
    }
}
