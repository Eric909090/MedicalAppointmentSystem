using MedicalAppointmentSystem.Api.Models;
using MedicalAppointmentSystem.Api.Services;

namespace MedicalAppointmentSystem.Tests;

public class AdminServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private AdminService Admin() => new(_t.NewContext(), _t.Time);
    private BookingService Booking() => new(_t.NewContext(), _t.Time);
    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task CreateSlot_ForExistingDoctorInFuture_Succeeds()
    {
        var (doc, _) = _t.AddDoctorWithSlot(24);
        var r = await Admin().CreateSlotAsync(doc.Id, TestDb.Now.UtcDateTime.AddDays(3), 30);
        Assert.True(r.Succeeded);
        Assert.Equal(30, (r.Value!.End - r.Value.Start).TotalMinutes);
    }

    [Fact]
    public async Task CreateSlot_InThePast_ReturnsInvalid()
    {
        var (doc, _) = _t.AddDoctorWithSlot(24);
        var r = await Admin().CreateSlotAsync(doc.Id, TestDb.Now.UtcDateTime.AddHours(-1), 30);
        Assert.Equal(ResultStatus.Invalid, r.Status);
    }

    [Fact]
    public async Task CreateSlot_OverlappingSameDoctor_ReturnsConflict()
    {
        var (doc, slot) = _t.AddDoctorWithSlot(24);
        var r = await Admin().CreateSlotAsync(doc.Id, slot.Start.AddMinutes(10), 30);
        Assert.Equal(ResultStatus.Conflict, r.Status);
    }

    [Fact]
    public async Task CreateSlot_UnknownDoctor_ReturnsNotFound()
    {
        var r = await Admin().CreateSlotAsync(777, TestDb.Now.UtcDateTime.AddDays(1), 30);
        Assert.Equal(ResultStatus.NotFound, r.Status);
    }

    [Fact]
    public async Task DeleteSlot_WithBooking_ReturnsConflict()
    {
        var (_, slot) = _t.AddDoctorWithSlot(24);
        await Booking().BookAsync("patient-1", slot.Id);
        var r = await Admin().DeleteSlotAsync(slot.Id);
        Assert.Equal(ResultStatus.Conflict, r.Status);
    }

    [Fact]
    public async Task DeleteSlot_Unbooked_Succeeds()
    {
        var (_, slot) = _t.AddDoctorWithSlot(24);
        Assert.True((await Admin().DeleteSlotAsync(slot.Id)).Succeeded);
    }

    [Fact]
    public async Task CreateSpecialty_DuplicateName_ReturnsConflict()
    {
        await Admin().CreateSpecialtyAsync("Dental Checkup");
        var r = await Admin().CreateSpecialtyAsync("Dental Checkup");
        Assert.Equal(ResultStatus.Conflict, r.Status);
    }

    [Fact]
    public async Task DeleteSpecialty_WithDoctors_ReturnsConflict()
    {
        var (doc, _) = _t.AddDoctorWithSlot(24);
        var r = await Admin().DeleteSpecialtyAsync(doc.SpecialtyId);
        Assert.Equal(ResultStatus.Conflict, r.Status);
    }

    [Fact]
    public async Task GetAllAppointments_FiltersByStatus()
    {
        var (doc, s1) = _t.AddDoctorWithSlot(24);
        var s2 = _t.AddSlot(doc.Id, s1.Start.AddHours(2));
        var a1 = await Booking().BookAsync("p1", s1.Id);
        await Booking().BookAsync("p2", s2.Id);
        await Booking().CancelAsync(a1.Value!.Id, "p1", false);

        var cancelled = await Admin().GetAllAppointmentsAsync(null, null, AppointmentStatus.Cancelled);
        var all = await Admin().GetAllAppointmentsAsync(null, null, null);

        Assert.Single(cancelled);
        Assert.Equal(2, all.Count);
    }
}
