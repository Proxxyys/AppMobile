namespace front.Views;

public partial class LoadingPage : ContentPage
{
    private readonly DatabaseService _db;
    private bool _initialized;

    public LoadingPage(DatabaseService db)
    {
        InitializeComponent();
        _db = db;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_initialized)
            return;
        _initialized = true;

        while (true)
        {
            try
            {
                await SeedData.InitializeAsync(_db);
                var nav = Navigation;
                await nav.PushAsync(AppServices.Get<LoginPage>());
                nav.RemovePage(this);
                return;
            }
            catch (Exception ex)
            {
                var message = ex is InvalidOperationException ? ex.Message : "Не удалось подготовить данные.";
                var retry = await DisplayAlertAsync("Ошибка инициализации БД", message + " Повторить попытку?", "Повторить", "Отмена");
                if (!retry) { _initialized = false; return; }
            }
        }
    }
}
