using MedicalAppointmentSystem.Api.Dtos;
using MedicalAppointmentSystem.Api.Models;
using MedicalAppointmentSystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MedicalAppointmentSystem.Api.Controllers;

[ApiController, Authorize, Route("api/appointments")]
public class AppointmentsController : ControllerBase
{
    private readonly IBookingService _booking;
    public AppointmentsController(IBookingService booking) => _booking = booking;

    [HttpPost, Authorize(Roles = Roles.Patient)]
    public async Task<ActionResult<AppointmentDto>> Book(BookAppointmentRequest req, CancellationToken ct)
    {
        var result = await _booking.BookAsync(this.UserId(), req.SlotId, ct);
        if (!result.Succeeded) return this.ToProblem(result);
        return Created($"/api/appointments/{result.Value!.Id}", result.Value);
    }

    [HttpGet("mine")]
    public async Task<ActionResult<List<AppointmentDto>>> Mine(CancellationToken ct) =>
        await _booking.GetMyAppointmentsAsync(this.UserId(), ct);

    /// <summary>Patients cancel their own; admins can cancel anyone's.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        var result = await _booking.CancelAsync(id, this.UserId(), User.IsInRole(Roles.Admin), ct);
        return result.Succeeded ? NoContent() : this.ToProblem(result);
    }
}
