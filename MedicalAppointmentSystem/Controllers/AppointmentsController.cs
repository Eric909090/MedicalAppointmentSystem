using MedicalAppointmentSystem.Data;
using MedicalAppointmentSystem.Models.ViewModels;
using MedicalAppointmentSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MedicalAppointmentSystem.Controllers;

/// <summary>A patient's own appointments: view and cancel.</summary>
[Authorize(Roles = AppRoles.Patient)]
public class AppointmentsController : Controller
{
    private readonly MedicalApiClient _api;
    private readonly TimeProvider _time;

    public AppointmentsController(MedicalApiClient api, TimeProvider time)
    {
        _api = api;
        _time = time;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var model = new MyAppointmentsViewModel();
        var result = await _api.GetMyAppointmentsAsync(ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.Error;
            return View(model);
        }

        var now = _time.GetUtcNow().UtcDateTime;
        model.Upcoming = result.Value!.Where(a => a.IsBooked && a.Start > now).OrderBy(a => a.Start).ToList();
        model.Past = result.Value!.Except(model.Upcoming).OrderByDescending(a => a.Start).ToList();
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var result = await _api.CancelAppointmentAsync(id, ct);
        if (result.Succeeded) TempData["Success"] = "Your appointment was cancelled. The time slot is free again.";
        else TempData["Error"] = $"Could not cancel the appointment: {result.Error}";
        return RedirectToAction(nameof(Index));
    }
}
