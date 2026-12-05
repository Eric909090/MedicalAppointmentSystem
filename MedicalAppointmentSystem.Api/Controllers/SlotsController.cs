using MedicalAppointmentSystem.Api.Dtos;
using MedicalAppointmentSystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MedicalAppointmentSystem.Api.Controllers;

[ApiController, Authorize, Route("api/slots")]
public class SlotsController : ControllerBase
{
    private readonly IBookingService _booking;
    public SlotsController(IBookingService booking) => _booking = booking;

    /// <summary>Future, still-free slots. Optional filters: ?specialtyId=1&amp;date=2026-12-10</summary>
    [HttpGet]
    public async Task<ActionResult<List<SlotDto>>> Available(int? specialtyId, DateOnly? date, CancellationToken ct) =>
        await _booking.GetAvailableSlotsAsync(specialtyId, date, ct);
}
