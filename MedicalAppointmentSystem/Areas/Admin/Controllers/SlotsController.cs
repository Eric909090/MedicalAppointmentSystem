using MedicalAppointmentSystem.Models.ViewModels;
using MedicalAppointmentSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedicalAppointmentSystem.Areas.Admin.Controllers;

/// <summary>Practitioner availability: publish new slots and remove free ones.</summary>
public class SlotsController : AdminControllerBase
{
    private readonly MedicalApiClient _api;
    public SlotsController(MedicalApiClient api) => _api = api;

    [HttpGet]
    public async Task<IActionResult> Index(int? specialtyId, DateOnly? date, CancellationToken ct) =>
        View(await BuildAsync(specialtyId, date, new SlotFormViewModel { Date = date }, ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind(Prefix = "NewSlot")] SlotFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(nameof(Index), await BuildAsync(null, form.Date, form, ct));

        var startUtc = DateTime.SpecifyKind(form.Date!.Value.ToDateTime(form.StartTime!.Value), DateTimeKind.Utc);
        var result = await _api.CreateSlotAsync(form.DoctorId, startUtc, form.DurationMinutes, ct);
        if (result.Succeeded)
        {
            var s = result.Value!;
            TempData["Success"] = $"Slot added for {s.DoctorName}: {s.Start:ddd MMM d, HH:mm}–{s.End:HH:mm} UTC.";
            return RedirectToAction(nameof(Index), new { date = form.Date!.Value.ToString("yyyy-MM-dd") });
        }
        ModelState.AddModelError(string.Empty, result.Error ?? "Could not add the slot.");
        return View(nameof(Index), await BuildAsync(null, form.Date, form, ct));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, int? specialtyId, DateOnly? date, CancellationToken ct)
    {
        Flash(await _api.DeleteSlotAsync(id, ct), "The slot was removed.", "Could not remove the slot");
        return RedirectToAction(nameof(Index), new { specialtyId, date = date?.ToString("yyyy-MM-dd") });
    }

    private async Task<AdminSlotsViewModel> BuildAsync(int? specialtyId, DateOnly? date, SlotFormViewModel form, CancellationToken ct)
    {
        var specialties = await _api.GetSpecialtiesAsync(ct);
        var doctors = await _api.GetDoctorsAsync(ct);
        var slots = await _api.GetAvailableSlotsAsync(specialtyId, date, ct);
        var error = new[] { specialties.Error, doctors.Error, slots.Error }.FirstOrDefault(e => e is not null);
        if (error is not null) TempData["Error"] = error;

        return new AdminSlotsViewModel
        {
            SpecialtyId = specialtyId,
            Date = date,
            Specialties = specialties.Value?.OrderBy(s => s.Name)
                .Select(s => new SelectListItem(s.Name, s.Id.ToString(), s.Id == specialtyId)).ToList() ?? new(),
            Doctors = doctors.Value?.OrderBy(d => d.FullName)
                .Select(d => new SelectListItem($"{d.FullName} ({d.Specialty})", d.Id.ToString(), d.Id == form.DoctorId)).ToList() ?? new(),
            Slots = slots.Value?.OrderBy(s => s.Start).ToList() ?? new(),
            NewSlot = form
        };
    }
}
