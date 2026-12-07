using System.Security.Claims;
using MedicalAppointmentSystem.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace MedicalAppointmentSystem.Api.Controllers;

public static class ApiControllerBaseExtensions
{
    /// <summary>The Identity user id carried in the JWT "sub" claim.</summary>
    public static string UserId(this ControllerBase c) => c.User.FindFirstValue("sub") ?? "";

    public static ActionResult ToProblem(this ControllerBase c, ServiceResult r) => r.Status switch
    {
        ResultStatus.NotFound => c.NotFound(new ProblemDetails { Title = r.Message, Status = 404 }),
        ResultStatus.Conflict => c.Conflict(new ProblemDetails { Title = r.Message, Status = 409 }),
        ResultStatus.Forbidden => c.StatusCode(403, new ProblemDetails { Title = r.Message, Status = 403 }),
        _ => c.BadRequest(new ProblemDetails { Title = r.Message, Status = 400 })
    };
}
