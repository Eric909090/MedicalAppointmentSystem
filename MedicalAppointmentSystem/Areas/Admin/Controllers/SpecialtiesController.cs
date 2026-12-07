using MedicalAppointmentSystem.Models.ViewModels;
using MedicalAppointmentSystem.Services;
using Microsoft.AspNetCore.Mvc;

namespace MedicalAppointmentSystem.Areas.Admin.Controllers;

/// <summary>Clinical services (specialties): create, rename, delete.</summary>
public class SpecialtiesController : AdminControllerBase
{
    private readonly MedicalApiClient _api;
    public SpecialtiesController(MedicalApiClient api) => _api = api;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await BuildAsync(new SpecialtyFormViewModel(), ct));

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind(Prefix = "NewSpecialty")] SpecialtyFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(nameof(Index), await BuildAsync(form, ct));

        var result = await _api.CreateSpecialtyAsync(form.Name.Trim(), ct);
        if (result.Succeeded)
        {
            TempData["Success"] = $"Service \"{result.Value!.Name}\" was added.";
            return RedirectToAction(nameof(Index));
        }
        ModelState.AddModelError("NewSpecialty.Name", result.Error ?? "Could not add the service.");
        return View(nameof(Index), await BuildAsync(form, ct));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var all = await _api.GetSpecialtiesAsync(ct);
        var specialty = all.Value?.FirstOrDefault(s => s.Id == id);
        if (specialty is null)
        {
            TempData["Error"] = all.Succeeded ? "That service no longer exists." : all.Error;
            return RedirectToAction(nameof(Index));
        }
        return View(new SpecialtyFormViewModel { Id = specialty.Id, Name = specialty.Name });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(SpecialtyFormViewModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await _api.UpdateSpecialtyAsync(form.Id, form.Name.Trim(), ct);
        if (result.Succeeded)
        {
            TempData["Success"] = $"Service renamed to \"{result.Value!.Name}\".";
            return RedirectToAction(nameof(Index));
        }
        ModelState.AddModelError(nameof(form.Name), result.Error ?? "Could not rename the service.");
        return View(form);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        Flash(await _api.DeleteSpecialtyAsync(id, ct), "The service was deleted.", "Could not delete the service");
        return RedirectToAction(nameof(Index));
    }

    private async Task<SpecialtiesViewModel> BuildAsync(SpecialtyFormViewModel form, CancellationToken ct)
    {
        var result = await _api.GetSpecialtiesAsync(ct);
        if (!result.Succeeded) TempData["Error"] = result.Error;
        return new SpecialtiesViewModel
        {
            Specialties = result.Value?.OrderBy(s => s.Name).ToList() ?? new(),
            NewSpecialty = form
        };
    }
}
