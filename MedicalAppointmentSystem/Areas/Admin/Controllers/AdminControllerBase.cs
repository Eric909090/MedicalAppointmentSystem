using MedicalAppointmentSystem.Data;
using MedicalAppointmentSystem.Models.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MedicalAppointmentSystem.Areas.Admin.Controllers;

/// <summary>Every clinic-coordinator screen: Admin area, Admin role only. (The API enforces the same rule.)</summary>
[Area("Admin"), Authorize(Roles = AppRoles.Admin)]
public abstract class AdminControllerBase : Controller
{
    /// <summary>Shows a success or error banner on the next page.</summary>
    protected void Flash(ApiResult result, string success, string failurePrefix)
    {
        if (result.Succeeded) TempData["Success"] = success;
        else TempData["Error"] = $"{failurePrefix}: {result.Error}";
    }
}
