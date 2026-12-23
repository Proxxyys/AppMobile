using front.Models;

namespace front.Views;

public partial class AppointmentEditPage : ContentPage
{
    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    private readonly int? _existingId;
    private readonly int? _initialDoctorId;
    private List<Doctor> _allDoctors = new();
    private Clinic? _selectedClinic;
    private bool _loaded;
    private bool _loading;
    private bool _saving;
    private bool _picking;

    public AppointmentEditPage(DatabaseService db, AuthService auth, AppointmentView? appointment = null)
    {
        InitializeComponent();
        _db = db;
        _auth = auth;
        _existingId = appointment?.Id;
        _initialDoctorId = appointment?.DoctorId;
        if (appointment != null)
        {
            HeaderLabel.Text = "Редактирование записи";
            DatePickerControl.Date = appointment.Date;
            TimePickerControl.Time = appointment.Time;
            ComplaintEditor.Text = appointment.Complaint;
            StatusPicker.SelectedItem = appointment.Status;
        }
        else
        {
            DatePickerControl.Date = DateTime.Today.AddDays(1);
            TimePickerControl.Time = new TimeSpan(10, 0, 0);
        }
        SaveButton.IsEnabled = false;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_loaded || _loading) return;
        _loading = true;
        try
        {
            var user = _auth.CurrentUser ?? throw new InvalidOperationException("Пользователь не авторизован.");
            _allDoctors = await _db.GetDoctorsAsync();
            if (_existingId.HasValue)
            {
                var value = await _db.GetAppointmentByIdAsync(_existingId.Value, user.Id)
                    ?? throw new InvalidOperationException("Запись не найдена.");
                _selectedClinic = await _db.GetClinicByIdAsync(value.ClinicId);
            }
            UpdateClinicLabels();
            UpdateDoctorsForClinic(_initialDoctorId);
            _loaded = true;
            SaveButton.IsEnabled = true;
        }
        catch (Exception)
        {
            ShowError("Не удалось загрузить данные записи. Вернитесь назад и попробуйте ещё раз.");
        }
        finally { _loading = false; }
    }

    private void UpdateClinicLabels()
    {
        ClinicNameLabel.Text = _selectedClinic?.Name ?? "Не выбрана";
        ClinicNameLabel.TextColor = _selectedClinic == null ? Colors.Gray : Color.FromArgb("#222");
        ClinicAddressLabel.Text = _selectedClinic?.Address ?? "";
    }

    private void UpdateDoctorsForClinic(int? selectedDoctorId)
    {
        var doctors = _selectedClinic == null ? _allDoctors
            : _allDoctors.Where(d => d.ClinicId == _selectedClinic.Id).ToList();
        DoctorPicker.ItemsSource = doctors;
        DoctorPicker.SelectedItem = doctors.FirstOrDefault(d => d.Id == selectedDoctorId);
    }

    private async void OnPickClinicClicked(object sender, EventArgs e)
    {
        if (_picking || _saving || !_loaded) return;
        _picking = true;
        try
        {
            var selectedDoctorId = (DoctorPicker.SelectedItem as Doctor)?.Id;
            var picker = AppServices.Get<ClinicPickerPage>();
            await Navigation.PushAsync(picker);
            var clinic = await picker.PickAsync();
            if (clinic == null || clinic.Id == _selectedClinic?.Id) return;
            _selectedClinic = clinic;
            UpdateClinicLabels();
            UpdateDoctorsForClinic(selectedDoctorId);
        }
        catch (Exception) { ShowError("Не удалось открыть выбор поликлиники."); }
        finally { _picking = false; }
    }

    private async void OnSaveClicked(object sender, EventArgs e)
    {
        if (_saving || !_loaded || _picking) return;
        ErrorLabel.IsVisible = false;
        if (_selectedClinic == null) { ShowError("Выберите поликлинику"); return; }
        if (DoctorPicker.SelectedItem is not Doctor doctor) { ShowError("Выберите врача"); return; }
        if (DatePickerControl.Date is not DateTime date || TimePickerControl.Time is not TimeSpan time)
        { ShowError("Укажите дату и время приёма"); return; }
        var user = _auth.CurrentUser;
        if (user == null) { ShowError("Пользователь не авторизован"); return; }
        _saving = true;
        SaveButton.IsEnabled = false;
        try
        {
            var existing = _existingId.HasValue
                ? await _db.GetAppointmentByIdAsync(_existingId.Value, user.Id) : null;
            if (_existingId.HasValue && existing == null)
            { ShowError("Запись не найдена"); return; }
            var appointment = new Appointment
            {
                Id = existing?.Id ?? 0,
                UserId = user.Id,
                DoctorId = doctor.Id,
                ClinicId = _selectedClinic.Id,
                Date = date.Date,
                Time = time,
                Complaint = ComplaintEditor.Text?.Trim() ?? "",
                Status = StatusPicker.SelectedItem?.ToString() ?? AppointmentRules.Planned,
                CreatedAt = existing?.CreatedAt ?? DateTime.Now
            };
            await _db.SaveAppointmentAsync(appointment, user.Id);
            await DisplayAlertAsync("Успех", _existingId.HasValue ? "Запись обновлена" : "Запись сохранена", "ОК");
            await Navigation.PopAsync();
        }
        catch (InvalidOperationException ex) { ShowError(ex.Message); }
        catch (Exception) { ShowError("Не удалось сохранить запись. Попробуйте ещё раз."); }
        finally { _saving = false; SaveButton.IsEnabled = true; }
    }

    private async void OnCancelClicked(object sender, EventArgs e)
    {
        if (!_saving) await Navigation.PopAsync();
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }
}
