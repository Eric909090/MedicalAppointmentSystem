using MedicalAppointmentSystem.Models.Api;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MedicalAppointmentSystem.Models.ViewModels;

public class SlotBrowserViewModel
{
    public int? SpecialtyId { get; set; }
    public DateOnly? Date { get; set; }
    public List<SelectListItem> Specialties { get; set; } = new();
    public List<SlotDto> Slots { get; set; } = new();
    public bool CanBook { get; set; }

    /// <summary>Slots grouped by UTC day, in order, for display.</summary>
    public IEnumerable<IGrouping<DateTime, SlotDto>> SlotsByDay =>
        Slots.OrderBy(s => s.Start).GroupBy(s => s.Start.Date);
}

public class MyAppointmentsViewModel
{
    public List<AppointmentDto> Upcoming { get; set; } = new();
    public List<AppointmentDto> Past { get; set; } = new();
}
