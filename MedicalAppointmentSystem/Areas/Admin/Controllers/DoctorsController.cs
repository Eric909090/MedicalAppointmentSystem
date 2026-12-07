using MedicalAppointmentSystem.Models.ViewModels;
using MedicalAppointmentSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedicalAppointmentSystem.Areas.Admin.Controllers;

/// <summary>Practitioners: list and add.</summary>
public class DoctorsController : AdminControllerBase
{
    private readonly MedicalApiClient _api;
    public DoctorsController(MedicalApiClient api) => _api = api;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await BuildAsync(new DoctorFormViewModel(), ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind(Prefix = "NewDoctor")] DoctorFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(nameof(Index), await BuildAsync(form, ct));

        var result = await _api.CreateDoctorAsync(form.FullName.Trim(), form.SpecialtyId, ct);
        if (result.Succeeded)
        {
            TempData["Success"] = $"{result.Value!.FullName} ({result.Value.Specialty}) was added.";
            return RedirectToAction(nameof(Index));
        }
        ModelState.AddModelError(string.Empty, result.Error ?? "Could not add the practitioner.");
        return View(nameof(Index), await BuildAsync(form, ct));
    }

    private async Task<DoctorsViewModel> BuildAsync(DoctorFormViewModel form, CancellationToken ct)
    {
        var doctors = await _api.GetDoctorsAsync(ct);
        var specialties = await _api.GetSpecialtiesAsync(ct);
        if (!doctors.Succeeded) TempData["Error"] = doctors.Error;
        else if (!specialties.Succeeded) TempData["Error"] = specialties.Error;

        return new DoctorsViewModel
        {
            Doctors = doctors.Value?.OrderBy(d => d.Specialty).ThenBy(d => d.FullName).ToList() ?? new(),
            Specialties = specialties.Value?.OrderBy(s => s.Name)
                .Select(s => new SelectListItem(s.Name, s.Id.ToString(), s.Id == form.SpecialtyId)).ToList() ?? new(),
            NewDoctor = form
        };
    }
}
