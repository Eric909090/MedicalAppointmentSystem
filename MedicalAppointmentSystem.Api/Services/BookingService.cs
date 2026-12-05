using MedicalAppointmentSystem.Api.Data;
using MedicalAppointmentSystem.Api.Dtos;
using MedicalAppointmentSystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointmentSystem.Api.Services;

public interface IBookingService
{
    Task<List<SlotDto>> GetAvailableSlotsAsync(int? specialtyId, DateOnly? date, CancellationToken ct = default);
    Task<ServiceResult<AppointmentDto>> BookAsync(string patientId, int slotId, CancellationToken ct = default);
    Task<List<AppointmentDto>> GetMyAppointmentsAsync(string patientId, CancellationToken ct = default);
    Task<ServiceResult> CancelAsync(int appointmentId, string userId, bool isAdmin, CancellationToken ct = default);
}

/// <summary>
/// ★ CONFLICT DETECTION LIVES HERE. Rules enforced when booking:
///  1. the slot must exist and still be in the future,
///  2. the doctor's slot must not already have an active appointment (same slot / doctor),
///  3. the patient must not have another active appointment that overlaps in time,
///  4. if two requests race past 2 and 3, the unique index in SQL Server rejects the loser
///     and we translate that into the same Conflict result.
/// A cancelled appointment frees the slot (filtered unique index).
/// </summary>
public class BookingService : IBookingService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _time;

    public BookingService(AppDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    public async Task<List<SlotDto>> GetAvailableSlotsAsync(int? specialtyId, DateOnly? date, CancellationToken ct = default)
    {
        var now = Now;
        var q = _db.Slots.AsNoTracking().Where(s => s.Start > now);

        if (specialtyId is not null)
            q = q.Where(s => s.Doctor!.SpecialtyId == specialtyId);

        if (date is not null)
        {
            var from = DateTime.SpecifyKind(date.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var to = from.AddDays(1);
            q = q.Where(s => s.Start >= from && s.Start < to);
        }

        return await q
            .Where(s => !_db.Appointments.Any(a =>
                a.DoctorId == s.DoctorId && a.Start == s.Start && a.Status == AppointmentStatus.Booked))
            .OrderBy(s => s.Start).ThenBy(s => s.DoctorId)
            .Select(s => new SlotDto(s.Id, s.DoctorId, s.Doctor!.FullName,
                s.Doctor.SpecialtyId, s.Doctor.Specialty!.Name, s.Start, s.End))
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<AppointmentDto>> BookAsync(string patientId, int slotId, CancellationToken ct = default)
    {
        var slot = await _db.Slots.AsNoTracking().FirstOrDefaultAsync(s => s.Id == slotId, ct);
        if (slot is null)
            return ServiceResult<AppointmentDto>.Fail(ResultStatus.NotFound, "Slot not found.");

        if (slot.Start <= Now)
            return ServiceResult<AppointmentDto>.Fail(ResultStatus.Invalid, "This slot is in the past.");

        // Rule 2: same doctor + same start time already booked.
        if (await IsSlotTakenAsync(slot.DoctorId, slot.Start, ct))
            return ServiceResult<AppointmentDto>.Fail(ResultStatus.Conflict, "This slot is already booked.");

        // Rule 3: the patient cannot be in two places at once (any doctor).
        var overlaps = await _db.Appointments.AnyAsync(a =>
            a.PatientId == patientId && a.Status == AppointmentStatus.Booked &&
            a.Start < slot.End && a.End > slot.Start, ct);
        if (overlaps)
            return ServiceResult<AppointmentDto>.Fail(ResultStatus.Conflict,
                "You already have an appointment that overlaps this time.");

        var appointment = new Appointment
        {
            SlotId = slot.Id,
            DoctorId = slot.DoctorId,
            Start = slot.Start,
            End = slot.End,
            PatientId = patientId,
            Status = AppointmentStatus.Booked,
            CreatedAtUtc = Now
        };
        _db.Appointments.Add(appointment);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Rule 4: lost a race against another request (unique index violation).
            _db.Entry(appointment).State = EntityState.Detached;
            if (await IsSlotTakenAsync(slot.DoctorId, slot.Start, ct))
                return ServiceResult<AppointmentDto>.Fail(ResultStatus.Conflict, "This slot was just booked by someone else.");
            throw;
        }

        var dto = await ProjectAppointments(_db.Appointments.AsNoTracking().Where(a => a.Id == appointment.Id))
            .SingleAsync(ct);
        return ServiceResult<AppointmentDto>.Ok(dto);
    }

    public Task<List<AppointmentDto>> GetMyAppointmentsAsync(string patientId, CancellationToken ct = default) =>
        ProjectAppointments(_db.Appointments.AsNoTracking().Where(a => a.PatientId == patientId)).ToListAsync(ct);

    public async Task<ServiceResult> CancelAsync(int appointmentId, string userId, bool isAdmin, CancellationToken ct = default)
    {
        var appt = await _db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId, ct);
        if (appt is null)
            return ServiceResult.Fail(ResultStatus.NotFound, "Appointment not found.");

        if (!isAdmin && appt.PatientId != userId)
            return ServiceResult.Fail(ResultStatus.Forbidden, "You can only cancel your own appointments.");

        if (appt.Status == AppointmentStatus.Cancelled)
            return ServiceResult.Fail(ResultStatus.Conflict, "Appointment is already cancelled.");

        if (appt.Start <= Now)
            return ServiceResult.Fail(ResultStatus.Invalid, "Past appointments cannot be cancelled.");

        appt.Status = AppointmentStatus.Cancelled;
        appt.CancelledAtUtc = Now;
        appt.CancelledBy = userId;
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    private Task<bool> IsSlotTakenAsync(int doctorId, DateTime start, CancellationToken ct) =>
        _db.Appointments.AnyAsync(a =>
            a.DoctorId == doctorId && a.Start == start && a.Status == AppointmentStatus.Booked, ct);

    internal static IQueryable<AppointmentDto> ProjectAppointments(IQueryable<Appointment> q) =>
        q.OrderBy(a => a.Start).Select(a => new AppointmentDto(
            a.Id, a.SlotId, a.DoctorId, a.Slot!.Doctor!.FullName, a.Slot.Doctor.Specialty!.Name,
            a.Start, a.End, a.Status.ToString(), a.PatientId));
}
