using Microsoft.Extensions.Logging;
using front.Views;


namespace front
{
    //MauiProgram отвечает за создание объекта MauiApp.
    public static class MauiProgram
    {

        public static MauiApp CreateMauiApp()
        {
            //Настройка шрифтов
            var builder = MauiApp.CreateBuilder();
            builder.UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            //Регистрация сервисов
            //Бд регистрируем как singleton чтобы страницы использовали общ. экземпляр сервиса, объект подключения к базе и механизм инициализации
            builder.Services.AddSingleton<DatabaseService>();
            builder.Services.AddSingleton<AuthService>();
            builder.Services.AddSingleton<AppointmentPdfService>();
            //Регистрация страниц
            builder.Services.AddTransient<LoginPage>();
            builder.Services.AddTransient<RegisterPage>();
            builder.Services.AddTransient<MainPage>();
            builder.Services.AddTransient<ProfilePage>();
            builder.Services.AddTransient<ClinicPickerPage>();

#if DEBUG
            builder.Logging.AddDebug();
#endif
            return builder.Build();
        }
    }
}
