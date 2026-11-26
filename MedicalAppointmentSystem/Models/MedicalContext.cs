using Microsoft.EntityFrameworkCore;

namespace MedicalAppointmentSystem.Models
{
    public class MedicalContext : DbContext
    {
        public MedicalContext(DbContextOptions<MedicalContext> options) : base(options)
        {
        }
    }
}
