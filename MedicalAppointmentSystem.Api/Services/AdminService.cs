using MedicalAppointmentSystem.Api.Data;
using MedicalAppointmentSystem.Api.Dtos;
using MedicalAppointmentSystem.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointmentSystem.Api.Services;

public interface IAdminService
{
    Task<List<SpecialtyDto>> GetSpecialtiesAsync(CancellationToken ct = default);
    Task<ServiceResult<SpecialtyDto>> CreateSpecialtyAsync(string name, CancellationToken ct = default);
    Task<ServiceResult<SpecialtyDto>> UpdateSpecialtyAsync(int id, string name, CancellationToken ct = default);
    Task<ServiceResult> DeleteSpecialtyAsync(int id, CancellationToken ct = default);

    Task<List<DoctorDto>> GetDoctorsAsync(CancellationToken ct = default);
    Task<ServiceResult<DoctorDto>> CreateDoctorAsync(string fullName, int specialtyId, CancellationToken ct = default);

    Task<ServiceResult<SlotDto>> CreateSlotAsync(int doctorId, DateTime startUtc, int durationMinutes, CancellationToken ct = default);
    Task<ServiceResult> DeleteSlotAsync(int id, CancellationToken ct = default);

    Task<List<AppointmentDto>> GetAllAppointmentsAsync(int? doctorId, DateOnly? date, AppointmentStatus? status, CancellationToken ct = default);
}

public class AdminService : IAdminService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _time;

    public AdminService(AppDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public Task<List<SpecialtyDto>> GetSpecialtiesAsync(CancellationToken ct = default) =>
        _db.Specialties.AsNoTracking().OrderBy(s => s.Name)
            .Select(s => new SpecialtyDto(s.Id, s.Name)).ToListAsync(ct);

    public async Task<ServiceResult<SpecialtyDto>> CreateSpecialtyAsync(string name, CancellationToken ct = default)
    {
        name = name.Trim();
        if (await _db.Specialties.AnyAsync(s => s.Name == name, ct))
            return ServiceResult<SpecialtyDto>.Fail(ResultStatus.Conflict, "A service with this name already exists.");

        var s = new Specialty { Name = name };
        _db.Specialties.Add(s);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<SpecialtyDto>.Ok(new SpecialtyDto(s.Id, s.Name));
    }

    public async Task<ServiceResult<SpecialtyDto>> UpdateSpecialtyAsync(int id, string name, CancellationToken ct = default)
    {
        name = name.Trim();
        var s = await _db.Specialties.FindAsync(new object[] { id }, ct);
        if (s is null)
            return ServiceResult<SpecialtyDto>.Fail(ResultStatus.NotFound, "Service not found.");
        if (await _db.Specialties.AnyAsync(x => x.Name == name && x.Id != id, ct))
            return ServiceResult<SpecialtyDto>.Fail(ResultStatus.Conflict, "A service with this name already exists.");

        s.Name = name;
        await _db.SaveChangesAsync(ct);
        return ServiceResult<SpecialtyDto>.Ok(new SpecialtyDto(s.Id, s.Name));
    }

    public async Task<ServiceResult> DeleteSpecialtyAsync(int id, CancellationToken ct = default)
    {
        var s = await _db.Specialties.FindAsync(new object[] { id }, ct);
        if (s is null)
            return ServiceResult.Fail(ResultStatus.NotFound, "Service not found.");
        if (await _db.Doctors.AnyAsync(d => d.SpecialtyId == id, ct))
            return ServiceResult.Fail(ResultStatus.Conflict, "Cannot delete a service that still has doctors.");

        _db.Specialties.Remove(s);
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    public Task<List<DoctorDto>> GetDoctorsAsync(CancellationToken ct = default) =>
        _db.Doctors.AsNoTracking().OrderBy(d => d.FullName)
            .Select(d => new DoctorDto(d.Id, d.FullName, d.SpecialtyId, d.Specialty!.Name)).ToListAsync(ct);

    public async Task<ServiceResult<DoctorDto>> CreateDoctorAsync(string fullName, int specialtyId, CancellationToken ct = default)
    {
        var specialty = await _db.Specialties.FindAsync(new object[] { specialtyId }, ct);
        if (specialty is null)
            return ServiceResult<DoctorDto>.Fail(ResultStatus.NotFound, "Service not found.");

        var d = new Doctor { FullName = fullName.Trim(), SpecialtyId = specialtyId };
        _db.Doctors.Add(d);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<DoctorDto>.Ok(new DoctorDto(d.Id, d.FullName, specialtyId, specialty.Name));
    }

    public async Task<ServiceResult<SlotDto>> CreateSlotAsync(int doctorId, DateTime startUtc, int durationMinutes, CancellationToken ct = default)
    {
        var doctor = await _db.Doctors.AsNoTracking().Include(d => d.Specialty)
            .FirstOrDefaultAsync(d => d.Id == doctorId, ct);
        if (doctor is null)
            return ServiceResult<SlotDto>.Fail(ResultStatus.NotFound, "Doctor not found.");

        var start = startUtc.Kind == DateTimeKind.Local ? startUtc.ToUniversalTime()
                                                         : DateTime.SpecifyKind(startUtc, DateTimeKind.Utc);
        if (start <= _time.GetUtcNow().UtcDateTime)
            return ServiceResult<SlotDto>.Fail(ResultStatus.Invalid, "A slot must start in the future.");

        var end = start.AddMinutes(durationMinutes);

        // The doctor cannot have two overlapping availability slots.
        if (await _db.Slots.AnyAsync(s => s.DoctorId == doctorId && s.Start < end && s.End > start, ct))
            return ServiceResult<SlotDto>.Fail(ResultStatus.Conflict, "This doctor already has a slot overlapping that time.");

        var slot = new Slot { DoctorId = doctorId, Start = start, End = end };
        _db.Slots.Add(slot);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<SlotDto>.Ok(new SlotDto(slot.Id, doctorId, doctor.FullName,
            doctor.SpecialtyId, doctor.Specialty!.Name, start, end));
    }

    public async Task<ServiceResult> DeleteSlotAsync(int id, CancellationToken ct = default)
    {
        var slot = await _db.Slots.FindAsync(new object[] { id }, ct);
        if (slot is null)
            return ServiceResult.Fail(ResultStatus.NotFound, "Slot not found.");

        if (await _db.Appointments.AnyAsync(a => a.SlotId == id, ct))
            return ServiceResult.Fail(ResultStatus.Conflict,
                "This slot has appointments (active or past). Cancel them instead of deleting the slot.");

        _db.Slots.Remove(slot);
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Ok();
    }

    public Task<List<AppointmentDto>> GetAllAppointmentsAsync(int? doctorId, DateOnly? date, AppointmentStatus? status, CancellationToken ct = default)
    {
        var q = _db.Appointments.AsNoTracking().AsQueryable();
        if (doctorId is not null) q = q.Where(a => a.DoctorId == doctorId);
        if (status is not null) q = q.Where(a => a.Status == status);
        if (date is not null)
        {
            var from = DateTime.SpecifyKind(date.Value.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);
            var to = from.AddDays(1);
            q = q.Where(a => a.Start >= from && a.Start < to);
        }
        return BookingService.ProjectAppointments(q).ToListAsync(ct);
    }
}
