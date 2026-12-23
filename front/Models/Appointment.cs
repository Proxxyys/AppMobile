using SQLite;

namespace front.Models
{
    public class Appointment
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }
        public int UserId { get; set; }
        public int DoctorId { get; set; }
        public int ClinicId { get; set; }
        public DateTime Date { get; set; }
        public TimeSpan Time { get; set; }
        public string Complaint { get; set; } = "";
        public string Status { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }
}
