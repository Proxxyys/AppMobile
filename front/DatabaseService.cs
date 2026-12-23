using front.Models;
using SQLite;

namespace front
{
    public class DatabaseService
    {
        private SQLiteAsyncConnection? _database;

        private readonly SemaphoreSlim _initLock = new(1, 1);

        public async Task InitializeAsync() => await Init();

        private async Task Init()
        {
            if (_database != null) return;
            await _initLock.WaitAsync();
            try
            {
                if (_database != null) return;
                var connection = new SQLiteAsyncConnection(Constants.DatabasePath, Constants.Flags);
                await connection.CreateTableAsync<User>();
                await connection.CreateTableAsync<Clinic>();
                await connection.CreateTableAsync<Doctor>();
                await connection.CreateTableAsync<Appointment>();

                var users = await connection.Table<User>().ToListAsync();
                if (users.GroupBy(u => u.Login).Any(g => g.Count() > 1))
                    throw new InvalidOperationException("В базе есть повторяющиеся логины. Нужна проверка данных; аккаунты не удалены.");
                var migrated = await Task.Run(() => users.Where(u => !PasswordService.IsHash(u.PasswordHash)).Select(u => { u.PasswordHash = PasswordService.Hash(u.PasswordHash); return u; }).ToList());
                await connection.RunInTransactionAsync(db =>
                {
                    foreach (var user in migrated) db.Update(user);
                    db.Execute("UPDATE Doctor SET WorkDayStartMinutes = 480, WorkDayEndMinutes = 1200 " +
                        "WHERE WorkDayStartMinutes IS NULL OR WorkDayEndMinutes IS NULL OR WorkDayEndMinutes <= WorkDayStartMinutes");
                    //Создаем индексы для ускорения поиска строк внутри таблиц
                    db.Execute("CREATE UNIQUE INDEX IF NOT EXISTS IX_User_Login ON User(Login)"); //Уникальный чтобы исключить дублирование
                    db.Execute("CREATE INDEX IF NOT EXISTS IX_Appointment_User ON Appointment(UserId)"); //Получение записей на прием принадлежащих пользователю
                    db.Execute("CREATE INDEX IF NOT EXISTS IX_Appointment_Doctor_Date ON Appointment(DoctorId, Date)");// Запись опред. врача на опред. дату
                    db.Execute("CREATE INDEX IF NOT EXISTS IX_Doctor_Clinic ON Doctor(ClinicId)"); //Получение списка врачей конкретной поликлиники
                });
                _database = connection;
            }
            finally { _initLock.Release(); }
        }
        //С помощью делегата, принимающего подключение к sqlite заполняем БД
        public async Task RunSeedAsync(Action<SQLiteConnection> seed)
        {
            await Init();
            await _database!.RunInTransactionAsync(seed);
        }

        //USERS
        public async Task<List<User>> GetUsersAsync()
        {
            await Init();
            return await _database!.Table<User>().ToListAsync();
        }

        public async Task<User?> GetUserByLoginAsync(string login)
        {
            await Init();
            return await _database!.Table<User>()
                .Where(u => u.Login == login)
                .FirstOrDefaultAsync();
        }

        public async Task<int> SaveUserAsync(User user)
        {
            await Init();
            if (string.IsNullOrWhiteSpace(user.Login) || string.IsNullOrWhiteSpace(user.FullName))
                throw new InvalidOperationException("Укажите логин и ФИО.");
            if (!PasswordService.IsHash(user.PasswordHash))
                user.PasswordHash = await Task.Run(() => PasswordService.Hash(user.PasswordHash));
            try
            {
                return user.Id != 0 ? await _database!.UpdateAsync(user) : await _database!.InsertAsync(user);
            }
            catch (SQLiteException ex) when (ex.Result == SQLite3.Result.Constraint)
            {
                throw new InvalidOperationException("Логин уже занят.", ex);
            }
        }

        //CLINICS
        public async Task<List<Clinic>> GetClinicsAsync()
        {
            await Init();
            return await _database!.Table<Clinic>().ToListAsync();
        }

        public async Task<Clinic?> GetClinicByIdAsync(int id)
        {
            await Init();
            return await _database!.Table<Clinic>().Where(c => c.Id == id).FirstOrDefaultAsync();
        }

        public async Task<int> SaveClinicAsync(Clinic clinic)
        {
            await Init();
            return clinic.Id != 0 ? await _database!.UpdateAsync(clinic) : await _database!.InsertAsync(clinic);
        }

        //DOCTORS
        public async Task<List<Doctor>> GetDoctorsAsync()
        {
            await Init();
            return await _database!.Table<Doctor>().ToListAsync();
        }

        public async Task<List<Doctor>> GetDoctorsByClinicAsync(int clinicId)
        {
            await Init();
            return await _database!.Table<Doctor>().Where(d => d.ClinicId == clinicId).ToListAsync();
        }

        public async Task<Doctor?> GetDoctorByIdAsync(int id)
        {
            await Init();
            return await _database!.Table<Doctor>().Where(d => d.Id == id).FirstOrDefaultAsync();
        }

        public async Task<int> SaveDoctorAsync(Doctor doctor)
        {
            await Init();
            return doctor.Id != 0 ? await _database!.UpdateAsync(doctor) : await _database!.InsertAsync(doctor);
        }

        //APPOINTMENTS
        public async Task<List<Appointment>> GetAppointmentsAsync()
        {
            await Init();
            return await _database!.Table<Appointment>().ToListAsync();
        }

        public async Task<List<Appointment>> GetAppointmentsByUserAsync(int userId)
        {
            await Init();
            return await _database!.Table<Appointment>().Where(a => a.UserId == userId).ToListAsync();
        }

        public async Task<int> SaveAppointmentAsync(Appointment appointment, int userId)
        {
            await Init();
            var affected = 0;
            await _database!.RunInTransactionAsync(db =>
            {
                if (appointment.UserId != userId || db.Find<User>(userId) == null)
                    throw new InvalidOperationException("Пользователь не авторизован.");
                var previous = appointment.Id == 0 ? null : db.Find<Appointment>(appointment.Id);
                if (appointment.Id != 0 && (previous == null || previous.UserId != userId))
                    throw new InvalidOperationException("Запись не найдена.");
                var doctor = db.Find<Doctor>(appointment.DoctorId) ?? throw new InvalidOperationException("Врач не найден.");
                if (db.Find<Clinic>(appointment.ClinicId) == null)
                    throw new InvalidOperationException("Поликлиника не найдена.");
                appointment.Date = appointment.Date.Date;
                AppointmentRules.Validate(appointment, doctor, previous, DateTime.Now);
                if (appointment.Status == AppointmentRules.Planned)
                {
                    var day = appointment.Date;
                    var nextDay = day.AddDays(1);
                    var candidates = db.Table<Appointment>().Where(a => a.Date >= day && a.Date < nextDay && a.Status == AppointmentRules.Planned).ToList();
                    foreach (var other in candidates)
                    {
                        if (!AppointmentRules.Overlaps(appointment, other)) continue;
                        if (other.DoctorId == appointment.DoctorId)
                            throw new InvalidOperationException("Это время у врача уже занято. Выберите другое.");
                        if (other.UserId == userId)
                            throw new InvalidOperationException("У вас уже есть запись на это время.");
                    }
                }
                affected = appointment.Id == 0 ? db.Insert(appointment) : db.Update(appointment);
            });
            return affected;
        }

        //Counts для проверки seed
        public async Task<int> GetUsersCountAsync()
        {
            await Init();
            return await _database!.Table<User>().CountAsync();
        }

        public async Task<int> GetClinicsCountAsync()
        {
            await Init();
            return await _database!.Table<Clinic>().CountAsync();
        }

        public async Task<int> GetDoctorsCountAsync()
        {
            await Init();
            return await _database!.Table<Doctor>().CountAsync();
        }

        public async Task<int> GetAppointmentsCountAsync()
        {
            await Init();
            return await _database!.Table<Appointment>().CountAsync();
        }
        public async Task<List<AppointmentView>> GetAppointmentViewsByUserAsync(int userId)
        {
            await Init();

            var appointments = await _database!.Table<Appointment>().Where(a => a.UserId == userId).ToListAsync();

            var doctors = (await _database.Table<Doctor>().ToListAsync()).ToDictionary(d => d.Id);
            var clinics = (await _database.Table<Clinic>().ToListAsync()).ToDictionary(c => c.Id);
            var result = new List<AppointmentView>();
            foreach (var a in appointments)
            {
                doctors.TryGetValue(a.DoctorId, out var doctor);
                clinics.TryGetValue(a.ClinicId, out var clinic);
                result.Add(new AppointmentView
                {
                    Id = a.Id,
                    UserId = a.UserId,
                    DoctorId = a.DoctorId,
                    ClinicId = a.ClinicId,
                    DoctorName = doctor?.FullName ?? "—",
                    Specialty = doctor?.Specialty ?? "",
                    ClinicName = clinic?.Name ?? "—",
                    ClinicAddress = clinic?.Address ?? "",
                    Date = a.Date,
                    Time = a.Time,
                    Complaint = a.Complaint,
                    Status = a.Status,
                    CreatedAt = a.CreatedAt
                });
            }

            // Сортируем по дате — ближайшие сверху
            return result.OrderBy(r => r.Date).ThenBy(r => r.Time).ToList();
        }
        public async Task DeleteAppointmentByIdAsync(int id, int userId)
        {
            await Init();
            await _database!.ExecuteAsync("DELETE FROM Appointment WHERE Id = ? AND UserId = ?", id, userId);
        }

        public async Task<Appointment?> GetAppointmentByIdAsync(int id, int userId)
        {
            await Init();
            return await _database!.Table<Appointment>().Where(a => a.Id == id && a.UserId == userId).FirstOrDefaultAsync();
        }
    }
}
