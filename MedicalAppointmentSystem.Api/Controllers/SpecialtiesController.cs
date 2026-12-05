using MedicalAppointmentSystem.Api.Dtos;
using MedicalAppointmentSystem.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MedicalAppointmentSystem.Api.Controllers;

[ApiController, Authorize, Route("api/specialties")]
public class SpecialtiesController : ControllerBase
{
    private readonly IAdminService _admin;
    public SpecialtiesController(IAdminService admin) => _admin = admin;

    [HttpGet]
    public async Task<ActionResult<List<SpecialtyDto>>> GetAll(CancellationToken ct) =>
        await _admin.GetSpecialtiesAsync(ct);
}
