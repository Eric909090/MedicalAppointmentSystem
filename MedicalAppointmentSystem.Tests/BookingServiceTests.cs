using MedicalAppointmentSystem.Api.Models;
using MedicalAppointmentSystem.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointmentSystem.Tests;

public class BookingServiceTests : IDisposable
{
    private readonly TestDb _t = new();
    private BookingService Service(out Api.Data.AppDbContext db)
    {
        db = _t.NewContext();
        return new BookingService(db, _t.Time);
    }
    public void Dispose() => _t.Dispose();

    // ---------- booking + conflict detection ----------

    [Fact]
    public async Task Book_FreeFutureSlot_Succeeds()
    {
        var (_, slot) = _t.AddDoctorWithSlot();
        var svc = Service(out _);

        var r = await svc.BookAsync("patient-1", slot.Id);

        Assert.True(r.Succeeded);
        Assert.Equal("Booked", r.Value!.Status);
        Assert.Equal("patient-1", r.Value.PatientId);
        Assert.Equal("Dr. Patel", r.Value.DoctorName);
    }

    [Fact]
    public async Task Book_UnknownSlot_ReturnsNotFound()
    {
        var r = await Service(out _).BookAsync("patient-1", 9999);
        Assert.Equal(ResultStatus.NotFound, r.Status);
    }

    [Fact]
    public async Task Book_PastSlot_ReturnsInvalid()
    {
        var (_, slot) = _t.AddDoctorWithSlot(hoursFromNow: -2);
        var r = await Service(out _).BookAsync("patient-1", slot.Id);
        Assert.Equal(ResultStatus.Invalid, r.Status);
    }

    [Fact]
    public async Task Book_SlotAlreadyBookedByAnotherPatient_ReturnsConflict()
    {
        var (_, slot) = _t.AddDoctorWithSlot();
        await Service(out _).BookAsync("patient-1", slot.Id);

        var r = await Service(out _).BookAsync("patient-2", slot.Id);

        Assert.Equal(ResultStatus.Conflict, r.Status);
    }

    [Fact]
    public async Task Book_SameSlotTwiceBySamePatient_ReturnsConflict()
    {
        var (_, slot) = _t.AddDoctorWithSlot();
        await Service(out _).BookAsync("patient-1", slot.Id);

        var r = await Service(out _).BookAsync("patient-1", slot.Id);

        Assert.Equal(ResultStatus.Conflict, r.Status);
    }

    [Fact]
    public async Task Book_OverlappingAppointmentWithAnotherDoctor_ReturnsConflict()
    {
        var (_, slotA) = _t.AddDoctorWithSlot(24, "Dr. Patel");
        var (docB, _) = _t.AddDoctorWithSlot(48, "Dr. Tremblay", "Dermatology");
        // Dr. Tremblay slot that starts 15 min into Dr. Patel's slot -> overlaps in time.
        var overlapping = _t.AddSlot(docB.Id, slotA.Start.AddMinutes(15));
        await Service(out _).BookAsync("patient-1", slotA.Id);

        var r = await Service(out _).BookAsync("patient-1", overlapping.Id);

        Assert.Equal(ResultStatus.Conflict, r.Status);
    }

    [Fact]
    public async Task Book_BackToBackSlots_BothSucceed()
    {
        var (doc, first) = _t.AddDoctorWithSlot();
        var second = _t.AddSlot(doc.Id, first.End); // starts exactly when the first ends
        var svc = Service(out _);

        var r1 = await svc.BookAsync("patient-1", first.Id);
        var r2 = await svc.BookAsync("patient-1", second.Id);

        Assert.True(r1.Succeeded);
        Assert.True(r2.Succeeded);
    }

    [Fact]
    public async Task Book_AfterPreviousBookingWasCancelled_SlotCanBeRebookedByOthers()
    {
        var (_, slot) = _t.AddDoctorWithSlot();
        var first = await Service(out _).BookAsync("patient-1", slot.Id);
        await Service(out _).CancelAsync(first.Value!.Id, "patient-1", isAdmin: false);

        var r = await Service(out _).BookAsync("patient-2", slot.Id);

        Assert.True(r.Succeeded);
    }

    [Fact]
    public async Task Book_AfterOwnCancellation_PatientCanBookSameSlotAgain()
    {
        var (_, slot) = _t.AddDoctorWithSlot();
        var first = await Service(out _).BookAsync("patient-1", slot.Id);
        await Service(out _).CancelAsync(first.Value!.Id, "patient-1", false);

        var r = await Service(out _).BookAsync("patient-1", slot.Id);

        Assert.True(r.Succeeded);
    }

    // ---------- database safety net ----------

    [Fact]
    public async Task UniqueIndex_RejectsTwoActiveAppointmentsForSameDoctorAndStart()
    {
        var (doc, slot) = _t.AddDoctorWithSlot();
        await using var db = _t.NewContext();
        db.Appointments.Add(NewAppointment(doc.Id, slot, "p1", AppointmentStatus.Booked));
        await db.SaveChangesAsync();

        db.Appointments.Add(NewAppointment(doc.Id, slot, "p2", AppointmentStatus.Booked));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task UniqueIndex_AllowsNewBookingWhenEarlierOneIsCancelled()
    {
        var (doc, slot) = _t.AddDoctorWithSlot();
        await using var db = _t.NewContext();
        db.Appointments.Add(NewAppointment(doc.Id, slot, "p1", AppointmentStatus.Cancelled));
        db.Appointments.Add(NewAppointment(doc.Id, slot, "p2", AppointmentStatus.Booked));

        await db.SaveChangesAsync(); // must not throw

        Assert.Equal(2, await db.Appointments.CountAsync());
    }

    // ---------- cancelling ----------

    [Fact]
    public async Task Cancel_OwnAppointment_Succeeds()
    {
        var (_, slot) = _t.AddDoctorWithSlot();
        var booked = await Service(out _).BookAsync("patient-1", slot.Id);

        var r = await Service(out var db).CancelAsync(booked.Value!.Id, "patient-1", false);

        Assert.True(r.Succeeded);
        Assert.Equal(AppointmentStatus.Cancelled, (await db.Appointments.SingleAsync()).Status);
    }

    [Fact]
    public async Task Cancel_SomeoneElsesAppointment_ReturnsForbidden()
    {
        var (_, slot) = _t.AddDoctorWithSlot();
        var booked = await Service(out _).BookAsync("patient-1", slot.Id);

        var r = await Service(out _).CancelAsync(booked.Value!.Id, "patient-2", false);

        Assert.Equal(ResultStatus.Forbidden, r.Status);
    }

    [Fact]
    public async Task Cancel_AsAdmin_CanCancelAnyAppointment()
    {
        var (_, slot) = _t.AddDoctorWithSlot();
        var booked = await Service(out _).BookAsync("patient-1", slot.Id);

        var r = await Service(out _).CancelAsync(booked.Value!.Id, "admin-1", isAdmin: true);

        Assert.True(r.Succeeded);
    }

    [Fact]
    public async Task Cancel_AlreadyCancelled_ReturnsConflict()
    {
        var (_, slot) = _t.AddDoctorWithSlot();
        var booked = await Service(out _).BookAsync("patient-1", slot.Id);
        await Service(out _).CancelAsync(booked.Value!.Id, "patient-1", false);

        var r = await Service(out _).CancelAsync(booked.Value!.Id, "patient-1", false);

        Assert.Equal(ResultStatus.Conflict, r.Status);
    }

    [Fact]
    public async Task Cancel_UnknownAppointment_ReturnsNotFound()
    {
        var r = await Service(out _).CancelAsync(12345, "patient-1", false);
        Assert.Equal(ResultStatus.NotFound, r.Status);
    }

    [Fact]
    public async Task Cancel_AppointmentThatAlreadyStarted_ReturnsInvalid()
    {
        var (_, slot) = _t.AddDoctorWithSlot(hoursFromNow: 1);
        var booked = await Service(out _).BookAsync("patient-1", slot.Id);
        _t.Time.Advance(TimeSpan.FromHours(2)); // appointment is now in the past

        var r = await Service(out _).CancelAsync(booked.Value!.Id, "patient-1", false);

        Assert.Equal(ResultStatus.Invalid, r.Status);
    }

    // ---------- browsing ----------

    [Fact]
    public async Task AvailableSlots_ExcludeBookedAndPastSlots()
    {
        var (doc, free) = _t.AddDoctorWithSlot(24);
        var booked = _t.AddSlot(doc.Id, free.Start.AddHours(2));
        _t.AddSlot(doc.Id, TestDb.Now.UtcDateTime.AddHours(-5)); // past
        await Service(out _).BookAsync("patient-1", booked.Id);

        var slots = await Service(out _).GetAvailableSlotsAsync(null, null);

        Assert.Equal(new[] { free.Id }, slots.Select(s => s.Id));
    }

    [Fact]
    public async Task AvailableSlots_FilterBySpecialty()
    {
        var (_, gpSlot) = _t.AddDoctorWithSlot(24, "Dr. Patel", "General Practice");
        var (derm, dermSlot) = _t.AddDoctorWithSlot(24, "Dr. Tremblay", "Dermatology");

        var slots = await Service(out _).GetAvailableSlotsAsync(derm.SpecialtyId, null);

        Assert.Equal(new[] { dermSlot.Id }, slots.Select(s => s.Id));
        Assert.DoesNotContain(slots, s => s.Id == gpSlot.Id);
    }

    [Fact]
    public async Task MyAppointments_ReturnsOnlyThePatientsOwn()
    {
        var (doc, s1) = _t.AddDoctorWithSlot(24);
        var s2 = _t.AddSlot(doc.Id, s1.Start.AddHours(3));
        await Service(out _).BookAsync("patient-1", s1.Id);
        await Service(out _).BookAsync("patient-2", s2.Id);

        var mine = await Service(out _).GetMyAppointmentsAsync("patient-1");

        var only = Assert.Single(mine);
        Assert.Equal("patient-1", only.PatientId);
    }

    private static Appointment NewAppointment(int doctorId, Slot slot, string patient, AppointmentStatus status) => new()
    {
        SlotId = slot.Id, DoctorId = doctorId, Start = slot.Start, End = slot.End,
        PatientId = patient, Status = status, CreatedAtUtc = TestDb.Now.UtcDateTime
    };
}
