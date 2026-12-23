using front;
using front.Models;
using SQLite;

var checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAILED: " + name);
    checks++;
    Console.WriteLine("PASS " + name);
}
async Task Reject(Func<Task> action, string name)
{
    try { await action(); }
    catch (InvalidOperationException) { Check(true, name); return; }
    throw new Exception("FAILED (accepted): " + name);
}
var folder = Path.Combine(Path.GetTempPath(), "medapp-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(folder);
Constants.DatabasePath = Path.Combine(folder, "clinic.db3");
var hash = PasswordService.Hash("Пароль123");
Check(hash != "Пароль123" && PasswordService.Verify("Пароль123", hash), "password hash round trip / Cyrillic");
Check(!PasswordService.Verify("wrong", hash), "wrong password rejected");
Check(hash != PasswordService.Hash("Пароль123"), "individual salts");
Check(!PasswordService.Verify("anything", "pbkdf2-sha256$600000$!$!"), "malformed hash rejected");
Check(!PasswordService.Verify("anything", "pbkdf2-sha256$99999999$!$!"), "invalid work factor rejected");

// Start with a database in the format used by the original application.
using (var legacy = new SQLiteConnection(Constants.DatabasePath))
{
    legacy.Execute("CREATE TABLE Doctor (Id INTEGER PRIMARY KEY AUTOINCREMENT, FullName TEXT, Specialty TEXT, ClinicId INTEGER)");
    legacy.Execute("INSERT INTO Doctor (FullName, Specialty, ClinicId) VALUES ('Legacy doctor', 'Therapist', 1)");
    legacy.CreateTable<User>();
    legacy.Insert(new User { Login = "legacy", FullName = "Старый пользователь", PasswordHash = "old-password" });
}
var db = new DatabaseService();
await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => db.InitializeAsync()));
var user = (await db.GetUserByLoginAsync("legacy"))!;
Check(PasswordService.Verify("old-password", user.PasswordHash), "legacy password migrated / concurrent initialization");
var legacyDoctor = (await db.GetDoctorsAsync()).Single();
Check(legacyDoctor.WorkDayStartMinutes == 480 && legacyDoctor.WorkDayEndMinutes == 1200, "legacy doctor schedule columns migrated");
await db.RunSeedAsync(c => c.Execute("DELETE FROM Doctor WHERE Id = ?", legacyDoctor.Id));
await SeedData.InitializeAsync(db);
var counts = (await db.GetUsersCountAsync(), await db.GetClinicsCountAsync(), await db.GetDoctorsCountAsync());
await SeedData.InitializeAsync(db);
Check(counts == (await db.GetUsersCountAsync(), await db.GetClinicsCountAsync(), await db.GetDoctorsCountAsync()), "seed is repeatable");
Check(counts.Item2 == 4 && counts.Item3 == 8, "demo clinic / doctor counts");
await db.RunSeedAsync(c => c.Execute("DELETE FROM Doctor WHERE Id = (SELECT MIN(Id) FROM Doctor)"));
await SeedData.InitializeAsync(db);
Check(await db.GetDoctorsCountAsync() == 8, "partial seed repaired");
await Reject(() => db.SaveUserAsync(new User { Login = "legacy", FullName = "Duplicate", PasswordHash = hash }), "login unique in database");
var second = new User { Login = "second", FullName = "Другой пациент", PasswordHash = hash };
await db.SaveUserAsync(second);
var doctors = await db.GetDoctorsAsync();
var doctor = doctors[0];
var otherDoctor = doctors.First(d => d.Id != doctor.Id);
var wrongClinicDoctor = doctors.First(d => d.ClinicId != doctor.ClinicId);
var tomorrow = DateTime.Today.AddDays(1);
Appointment New(int uid, Doctor? d = null, int hour = 10, int minute = 0) => new()
{
    UserId = uid, DoctorId = (d ?? doctor).Id, ClinicId = (d ?? doctor).ClinicId,
    Date = tomorrow, Time = new TimeSpan(hour, minute, 0), Status = AppointmentRules.Planned,
    Complaint = "Головная боль", CreatedAt = DateTime.Now
};
var first = New(user.Id);
await db.SaveAppointmentAsync(first, user.Id);
Check(first.Id > 0, "appointment saved");
await Reject(() => db.SaveAppointmentAsync(New(second.Id), second.Id), "doctor double booking rejected");
await Reject(() => db.SaveAppointmentAsync(New(second.Id, minute: 15), second.Id), "overlapping doctor appointment rejected");
await Reject(() => db.SaveAppointmentAsync(New(user.Id, otherDoctor, minute: 15), user.Id), "patient overlap rejected across doctors");
var adjacent = New(second.Id, hour: 10, minute: 30);
await db.SaveAppointmentAsync(adjacent, second.Id);
Check(adjacent.Id > 0, "adjacent slot accepted");
await db.SaveAppointmentAsync(first, user.Id);
Check((await db.GetAppointmentsByUserAsync(user.Id)).Count == 1, "editing own slot does not conflict with itself");
var past = New(user.Id); past.Date = DateTime.Today.AddDays(-1);
await Reject(() => db.SaveAppointmentAsync(past, user.Id), "past appointment rejected");
var earlierToday = New(user.Id); earlierToday.Date = DateTime.Today; earlierToday.Time = TimeSpan.Zero;
await Reject(() => db.SaveAppointmentAsync(earlierToday, user.Id), "elapsed time today rejected");
var wrongClinic = New(user.Id); wrongClinic.DoctorId = wrongClinicDoctor.Id;
await Reject(() => db.SaveAppointmentAsync(wrongClinic, user.Id), "doctor / clinic mismatch rejected");
await Reject(() => db.SaveAppointmentAsync(New(user.Id, hour: 7), user.Id), "before work hours rejected");
await Reject(() => db.SaveAppointmentAsync(New(user.Id, hour: 19, minute: 45), user.Id), "appointment must finish within work hours");
await Reject(() => db.SaveAppointmentAsync(first, second.Id), "write ownership enforced");
Check(await db.GetAppointmentByIdAsync(first.Id, second.Id) == null, "read ownership enforced");
await db.DeleteAppointmentByIdAsync(first.Id, second.Id);
Check(await db.GetAppointmentByIdAsync(first.Id, user.Id) != null, "delete ownership enforced");
first.Status = AppointmentRules.Cancelled;
await db.SaveAppointmentAsync(first, user.Id);
var replacement = New(second.Id);
await db.SaveAppointmentAsync(replacement, second.Id);
Check(replacement.Id > 0, "cancelled slot can be booked");
first.Status = AppointmentRules.Planned;
await Reject(() => db.SaveAppointmentAsync(first, user.Id), "reactivation checks conflicts");
Check((await db.GetAppointmentByIdAsync(first.Id, user.Id))!.Status == AppointmentRules.Cancelled, "failed edit does not change database");
var tasks = new[] { New(user.Id, hour: 14), New(second.Id, hour: 14) }
    .Select(async a => { try { await db.SaveAppointmentAsync(a, a.UserId); return true; } catch (InvalidOperationException) { return false; } });
Check((await Task.WhenAll(tasks)).Count(ok => ok) == 1, "concurrent booking serialized");
var before = await db.GetClinicsCountAsync();
try { await db.RunSeedAsync(c => { c.Insert(new Clinic { Name = "Rollback" }); throw new InvalidOperationException(); }); }
catch (InvalidOperationException) { }
Check(await db.GetClinicsCountAsync() == before, "seed transaction rolls back on failure");
var views = await db.GetAppointmentViewsByUserAsync(second.Id);
Check(views.All(v => v.DoctorName != "—" && v.ClinicName != "—"), "appointment view contains doctor and clinic");
var sample = views.First();
sample.Complaint = "Периодическая головная боль. Просьба уточнить время приёма.";
var output = args.Length > 0 ? args[0] : folder;
Directory.CreateDirectory(output);
AppointmentPdfWriter.Write(Path.Combine(output, "appointment-example.pdf"), sample, "Иванов Иван Иванович");
sample.Complaint = string.Join("\n", Enumerable.Repeat("Длинный комментарий: " + new string('Я', 180) + " текст с переносами и кириллицей.", 80));
AppointmentPdfWriter.Write(Path.Combine(output, "appointment-long.pdf"), sample, "Пациент с длинным именем");
Check(new FileInfo(Path.Combine(output, "appointment-example.pdf")).Length > 1000, "PDF generated with embedded Cyrillic font");
Check(new FileInfo(Path.Combine(output, "appointment-long.pdf")).Length > 1000, "long PDF generated");
// Детерминированная проверка прогресса без ожидания реального таймера.
var created = new DateTime(2030, 1, 1, 10, 0, 0);
var countdown = new AppointmentView
{
    CreatedAt = created, Date = created.Date.AddDays(1),
    Time = TimeSpan.FromHours(10), Status = AppointmentRules.Planned
};
countdown.UpdateCountdown(created);
Check(countdown.StartProgress == 0 && countdown.TimeRemainingText == "До приёма: 1 дн. 00:00:00", "countdown starts at zero / days displayed");
var changes = new HashSet<string?>();
countdown.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
countdown.UpdateCountdown(created.AddHours(12));
Check(countdown.StartProgress == 0.5 && countdown.TimeRemainingText == "До приёма: 12:00:00", "half the waiting interval gives 50 percent");
Check(changes.Contains(nameof(AppointmentView.StartProgress)) && changes.Contains(nameof(AppointmentView.TimeRemainingText)), "countdown notifies UI bindings");
countdown.UpdateCountdown(created.AddDays(1).AddMilliseconds(-100));
Check(countdown.StartProgress < 1 && countdown.TimeRemainingText == "До приёма: 00:00:01", "fractional final second rounds up");
countdown.UpdateCountdown(created.AddDays(1));
Check(countdown.StartProgress == 1 && countdown.TimeRemainingText == "Время начала приёма наступило", "start time fills the bar");
countdown.UpdateCountdown(created.AddDays(2));
Check(countdown.StartProgress == 1, "past appointment remains full");
countdown.Status = AppointmentRules.Cancelled;
countdown.UpdateCountdown(created);
Check(countdown.StartProgress == 0 && countdown.TimeRemainingText == "Приём отменён", "cancelled appointment has no active countdown");
countdown.Status = AppointmentRules.Completed;
countdown.UpdateCountdown(created);
Check(countdown.StartProgress == 1 && countdown.TimeRemainingText == "Приём завершён", "completed appointment has no active countdown");
countdown.Status = AppointmentRules.Planned;
countdown.CreatedAt = default;
countdown.UpdateCountdown(created);
Check(countdown.StartProgress == 0 && countdown.TimeRemainingText.Contains("1 дн."), "legacy missing creation date remains finite");
countdown.CreatedAt = created.AddDays(2);
countdown.UpdateCountdown(created);
Check(countdown.StartProgress == 0, "invalid creation interval avoids division by zero");
countdown.CreatedAt = created;
countdown.UpdateCountdown(created.AddHours(-1));
Check(countdown.StartProgress == 0, "clock before creation clamps to zero");
countdown.Date = countdown.Date.AddDays(1);
countdown.UpdateCountdown(created.AddHours(12));
Check(countdown.StartProgress == 0.25, "rescheduled start recalculates progress");
Check(views.All(v => v.CreatedAt == (db.GetAppointmentByIdAsync(v.Id, second.Id).GetAwaiter().GetResult())!.CreatedAt), "view preserves stored creation date");
Console.WriteLine($"ALL {checks} CHECKS PASSED");
