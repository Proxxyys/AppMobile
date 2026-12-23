using front.Models;
using Microsoft.Maui.Dispatching;

namespace front.Views;

public partial class MainPage : ContentPage
{
    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    private bool _loading;
    private readonly IDispatcherTimer _countdownTimer;
    private List<AppointmentView> _appointments = new();
    private readonly HashSet<int> _exporting = new();
    public MainPage(DatabaseService db, AuthService auth)
    {
        InitializeComponent();

        _db = db;
        _auth = auth;
        _countdownTimer = Dispatcher.CreateTimer();
        _countdownTimer.Interval = TimeSpan.FromSeconds(1);
        _countdownTimer.Tick += OnCountdownTick;

    }
    protected override void OnAppearing()
    {
        base.OnAppearing();
        UpdateCountdowns();
        _countdownTimer.Start();
        _ = LoadDataAsync();
    }

    protected override void OnDisappearing()
    {
        _countdownTimer.Stop();
        base.OnDisappearing();
    }

    private void OnCountdownTick(object? sender, EventArgs e) => UpdateCountdowns();

    private void UpdateCountdowns()
    {
        var now = DateTime.Now;
        foreach (var appointment in _appointments)
            appointment.UpdateCountdown(now);
    }

    private async Task LoadDataAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            var user = _auth.CurrentUser;
            if (user == null)
            {
                HelloLabel.Text = "Здравствуйте, гость";
                SubLabel.Text = "Ваши записи: 0";
                _appointments = new List<AppointmentView>();
                AppointmentsView.ItemsSource = _appointments;
                return;
            }

            HelloLabel.Text = $"Здравствуйте, {user.FullName}";

            var appointments = await _db.GetAppointmentViewsByUserAsync(user.Id);
            SubLabel.Text = $"Ваши записи: {appointments.Count}";
            _appointments = appointments;
            UpdateCountdowns();
            AppointmentsView.ItemsSource = _appointments;
        }
        catch (Exception) { await DisplayAlertAsync("Ошибка", "Не удалось загрузить записи.", "ОК"); }
        finally { _loading = false; }
    }

    private async void OnRefreshing(object sender, EventArgs e)
    {
        try { await LoadDataAsync(); }
        finally { Refresh.IsRefreshing = false; }
    }

    private async void OnAddClicked(object sender, EventArgs e)
        => await Navigation.PushAsync(new AppointmentEditPage(_db, _auth));

    private async void OnEditClicked(object sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not AppointmentView appt) return;

        await Navigation.PushAsync(new AppointmentEditPage(_db, _auth, appt));
    }

    private async void OnDeleteClicked(object sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not AppointmentView appt) return;

        bool ok = await DisplayAlertAsync("Удаление", $"Удалить запись к {appt.DoctorName}?", "Да", "Нет");
        if (!ok) return;

        // Удаляем через объект Appointment, найденный по Id
        var user = _auth.CurrentUser;
        if (user == null) return;
        try
        {
            await _db.DeleteAppointmentByIdAsync(appt.Id, user.Id);
            await LoadDataAsync();
        }
        catch (Exception) { await DisplayAlertAsync("Ошибка", "Не удалось удалить запись.", "ОК"); }
    }

    private async void OnExportPdfClicked(object sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not AppointmentView appointment) return;
        var user = _auth.CurrentUser;
        if (user == null || user.Id != appointment.UserId || !_exporting.Add(appointment.Id)) return;
        button.IsEnabled = false;
        try
        {
            var path = await AppServices.Get<AppointmentPdfService>().ExportAsync(appointment, user.FullName);
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "Экспорт записи в PDF",
                File = new ShareFile(path, "application/pdf")
            });
        }
        catch (Exception)
        {
            await DisplayAlertAsync("Ошибка экспорта", "Не удалось создать или передать PDF. Попробуйте ещё раз.", "ОК");
        }
        finally { _exporting.Remove(appointment.Id); button.IsEnabled = true; }
    }

    private async void OnProfileClicked(object sender, EventArgs e)
        => await Navigation.PushAsync(AppServices.Get<ProfilePage>());

    private async void OnLogoutClicked(object sender, EventArgs e)
    {
        bool ok = await DisplayAlertAsync("Выход", "Выйти из аккаунта?", "Да", "Нет");
        if (!ok) return;

        _auth.Logout();

        await Navigation.PushAsync(AppServices.Get<LoginPage>());
        Navigation.RemovePage(this);
    }

}