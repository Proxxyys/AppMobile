using front.Models;

namespace front
{
    public static class SeedData
    {
        public static async Task InitializeAsync(DatabaseService db)
        {
            await db.InitializeAsync();
            var demoPassword = await Task.Run(() => PasswordService.Hash("admin"));
            await db.RunSeedAsync(connection =>
            {

                //Тестовый пользователь
                var admin = new User
                {
                    Login = "admin",
                    PasswordHash = demoPassword,
                    FullName = "Иванов Иван Иванович",
                    Phone = "+7 900 000-00-00",
                    Email = "admin@mail.ru",
                    CreatedAt = DateTime.Now
                };
#if DEBUG
                if (connection.Table<User>().Count() == 0) connection.Insert(admin);
#endif

                //Поликлиники
                var clinic1 = new Clinic
                {
                    Name = "Городская поликлиника №1",
                    Address = "ул. Красная, 10",
                    Latitude = 45.0400,
                    Longitude = 38.9800
                };
                var existingClinic1 = connection.Table<Clinic>().FirstOrDefault(c => c.Name == clinic1.Name);
                if (existingClinic1 == null) connection.Insert(clinic1);
                else clinic1.Id = existingClinic1.Id;

                var clinic2 = new Clinic
                {
                    Name = "Поликлиника №5 «Центральная»",
                    Address = "ул. Ставропольская, 25",
                    Latitude = 45.0300,
                    Longitude = 38.9700
                };
                var existingClinic2 = connection.Table<Clinic>().FirstOrDefault(c => c.Name == clinic2.Name);
                if (existingClinic2 == null) connection.Insert(clinic2);
                else clinic2.Id = existingClinic2.Id;

                var clinic3 = new Clinic
                {
                    Name = "Клиника «Здоровье»",
                    Address = "ул. Северная, 8",
                    Latitude = 45.0450,
                    Longitude = 38.9650
                };
                var existingClinic3 = connection.Table<Clinic>().FirstOrDefault(c => c.Name == clinic3.Name);
                if (existingClinic3 == null) connection.Insert(clinic3);
                else clinic3.Id = existingClinic3.Id;

                var clinic4 = new Clinic
                {
                    Name = "Поликлиника №12",
                    Address = "ул. Арбатская, 42",
                    Latitude = 45.0250,
                    Longitude = 38.9900
                };
                var existingClinic4 = connection.Table<Clinic>().FirstOrDefault(c => c.Name == clinic4.Name);
                if (existingClinic4 == null) connection.Insert(clinic4);
                else clinic4.Id = existingClinic4.Id;

                //Врачи
                var doctors = new List<Doctor>
                {
                    new Doctor { FullName = "Петрова Анна Сергеевна",     Specialty = "Терапевт",  ClinicId = clinic1.Id },
                    new Doctor { FullName = "Смирнов Олег Иванович",      Specialty = "Кардиолог", ClinicId = clinic1.Id },

                    new Doctor { FullName = "Кузнецова Мария Петровна",   Specialty = "Невролог",  ClinicId = clinic2.Id },
                    new Doctor { FullName = "Соколов Дмитрий Андреевич",  Specialty = "Стоматолог",ClinicId = clinic2.Id },

                    new Doctor { FullName = "Морозова Елена Викторовна",  Specialty = "Окулист",   ClinicId = clinic3.Id },
                    new Doctor { FullName = "Волков Игорь Николаевич",    Specialty = "Хирург",    ClinicId = clinic3.Id },

                    new Doctor { FullName = "Зайцева Ольга Дмитриевна",   Specialty = "Педиатр",   ClinicId = clinic4.Id },
                    new Doctor { FullName = "Лебедев Артём Сергеевич",    Specialty = "Терапевт",  ClinicId = clinic4.Id }
                };

                foreach (var doctor in doctors)
                {
                    if (!connection.Table<Doctor>().Any(d => d.FullName == doctor.FullName && d.ClinicId == doctor.ClinicId))
                        connection.Insert(doctor);
                }
            });
        }
    }
}