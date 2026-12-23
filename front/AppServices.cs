using Microsoft.Extensions.DependencyInjection;

namespace front;
//вспомогательный класс для получения объектов зарегистрированных классов из DI контейнера => Класс объект = AppServices.Get<Класс>();
internal static class AppServices
{
    public static T Get<T>() where T : notnull => (Application.Current?.Handler?.MauiContext?.Services?? throw new InvalidOperationException("Сервисы приложения ещё не готовы."))
        .GetRequiredService<T>();
}
