using SQLite;

namespace front.Models
{
    public class Doctor
    {
        [PrimaryKey, AutoIncrement]
        public int Id { get; set; }
        public string FullName { get; set; } = "";
        public string Specialty { get; set; } = "";
        public int ClinicId { get; set; }

        public int WorkDayStartMinutes { get; set; } = 8 * 60;
        public int WorkDayEndMinutes { get; set; } = 20 * 60;

        [Ignore]
        public string Display => $"{FullName} ({Specialty})";
    }
}