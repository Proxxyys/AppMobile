using front.Models;

namespace front;

public static class AppointmentRules
{
    public const string Planned = "Запланирован";
    public const string Completed = "Завершен";
    public const string Cancelled = "Отменен";
    public const int DurationMinutes = 30;

    public static void Validate(Appointment value, Doctor doctor, Appointment? previous, DateTime now)
    {
        if (doctor.ClinicId != value.ClinicId)
            throw new InvalidOperationException("Врач не работает в выбранной поликлинике.");
        if (value.Status != Planned && value.Status != Completed && value.Status != Cancelled)
            throw new InvalidOperationException("Неизвестный статус записи.");
        if (value.Time < TimeSpan.Zero || value.Time >= TimeSpan.FromDays(1))
            throw new InvalidOperationException("Некорректное время приёма.");
        var start = value.Date.Date + value.Time;
        var changedSlot = previous == null || previous.Date.Date != value.Date.Date
            || previous.Time != value.Time || previous.DoctorId != value.DoctorId
            || previous.ClinicId != value.ClinicId;
        var reactivated = previous?.Status != Planned && value.Status == Planned;
        if ((changedSlot || reactivated) && start <= now)
            throw new InvalidOperationException("Дата и время приёма должны быть в будущем."); 
        if (changedSlot && (value.Time.TotalMinutes < doctor.WorkDayStartMinutes
            || value.Time.TotalMinutes + DurationMinutes > doctor.WorkDayEndMinutes))
            throw new InvalidOperationException($"Приём доступен с {TimeSpan.FromMinutes(doctor.WorkDayStartMinutes):hh\\:mm} до {TimeSpan.FromMinutes(doctor.WorkDayEndMinutes):hh\\:mm} (длительность {DurationMinutes} минут).");
    }

    public static bool Overlaps(Appointment a, Appointment b) =>
        a.Id != b.Id && a.Status == Planned && b.Status == Planned
        && a.Date.Date + a.Time < b.Date.Date + b.Time + TimeSpan.FromMinutes(DurationMinutes)
        && b.Date.Date + b.Time < a.Date.Date + a.Time + TimeSpan.FromMinutes(DurationMinutes);
}
