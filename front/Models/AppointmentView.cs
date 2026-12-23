using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Text;

namespace front.Models
{
    public class AppointmentView : INotifyPropertyChanged
    {
        public int Id { get; set; }              
        public int UserId { get; set; }
        public int DoctorId { get; set; }
        public int ClinicId { get; set; }

        public string DoctorName { get; set; } = "";
        public string Specialty { get; set; } = "";
        public string ClinicName { get; set; } = "";
        public string ClinicAddress { get; set; } = "";

        public DateTime Date { get; set; }
        public TimeSpan Time { get; set; }
        public DateTime CreatedAt { get; set; }
        public string Complaint { get; set; } = "";
        public string Status { get; set; } = "";
        public event PropertyChangedEventHandler? PropertyChanged;

        public double StartProgress { get; private set; }
        public string TimeRemainingText { get; private set; } = "";

        public void UpdateCountdown(DateTime now)
        {
            var start = Date.Date + Time;
            double progress;
            string text;
            if (Status == AppointmentRules.Cancelled)
            {
                progress = 0;
                text = "Приём отменён";
            }
            else if (Status == AppointmentRules.Completed)
            {
                progress = 1;
                text = "Приём завершён";
            }
            else if (now >= start)
            {
                progress = 1;
                text = "Время начала приёма наступило";
            }
            else
            {
                progress = CreatedAt == default || CreatedAt >= start
                    ? 0
                    : Math.Clamp((now - CreatedAt).TotalSeconds / (start - CreatedAt).TotalSeconds, 0, 1);
                var remaining = TimeSpan.FromSeconds(Math.Ceiling((start - now).TotalSeconds));
                var clock = $"{remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";
                text = remaining.Days > 0
                    ? $"До приёма: {remaining.Days} дн. {clock}"
                    : $"До приёма: {clock}";
            }

            if (StartProgress != progress)
            {
                StartProgress = progress;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StartProgress)));
            }
            if (TimeRemainingText != text)
            {
                TimeRemainingText = text;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TimeRemainingText)));
            }
        }
    }
}
