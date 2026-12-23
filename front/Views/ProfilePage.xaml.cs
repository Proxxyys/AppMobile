using System.Net.Mail;
using front.Models;
namespace front.Views;

public partial class ProfilePage : ContentPage
{
    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    public ProfilePage(DatabaseService db, AuthService auth)
    {
        InitializeComponent();

        _db = db;
        _auth = auth;

    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        var user = _auth.CurrentUser;
        if (user == null)
        {
            _ = Navigation.PopAsync();
            return;
        }

        NameLabel.Text = user.FullName;
        LoginLabel.Text = "@" + user.Login;
        FullNameEntry.Text = user.FullName;
        PhoneEntry.Text = user.Phone;
        EmailEntry.Text = user.Email;
        PasswordEntry.Text = ""; // всегда пустое
        StatusLabel.IsVisible = false;
    }

    private async void OnSaveClicked(object sender, EventArgs e)
    {
        if (!SaveButton.IsEnabled) return;
        var user = _auth.CurrentUser;
        if (user == null)
        {
            await Navigation.PopAsync();
            return;
        }

        var fio = FullNameEntry.Text?.Trim() ?? "";
        var phone = PhoneEntry.Text?.Trim() ?? "";
        var email = EmailEntry.Text?.Trim() ?? "";
        var newPassword = PasswordEntry.Text ?? "";

        if (string.IsNullOrWhiteSpace(fio))
        {
            await DisplayAlertAsync("Ошибка", "ФИО не может быть пустым", "ОК");
            return;
        }

        if (!string.IsNullOrWhiteSpace(email) && !IsValidEmail(email))
        {
            await DisplayAlertAsync("Ошибка", "Некорректный email", "ОК");
            return;
        }

        if (!string.IsNullOrWhiteSpace(phone) && !IsValidPhone(phone))
        {
            await DisplayAlertAsync("Ошибка", "Некорректный номер телефона", "ОК");
            return;
        }

        SaveButton.IsEnabled = false;

        try
        {
            var updated = new User
            {
                Id = user.Id, Login = user.Login, CreatedAt = user.CreatedAt,
                FullName = fio, Phone = phone, Email = email,
                PasswordHash = string.IsNullOrWhiteSpace(newPassword) ? user.PasswordHash
                    : await Task.Run(() => PasswordService.Hash(newPassword))
            };
            await _db.SaveUserAsync(updated);
            user = updated;

            // Обновляем данные и на странице и в AuthService
            _auth.SetUser(user);
            NameLabel.Text = user.FullName;
            LoginLabel.Text = "@" + user.Login;

            PasswordEntry.Text = "";

            StatusLabel.Text = "✔ Данные сохранены";
            StatusLabel.IsVisible = true;
            await Task.Delay(2000);
            StatusLabel.IsVisible = false;
        }
        catch (Exception)
        {
            await DisplayAlertAsync("Ошибка", "Не удалось сохранить профиль. Попробуйте ещё раз.", "ОК");
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }

    private async void OnBackClicked(object sender, EventArgs e)
        => await Navigation.PopAsync();

    private static bool IsValidEmail(string email)
    {
        try
        {
            var addr = new MailAddress(email);
            return addr.Address == email;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsValidPhone(string phone)
    {
        var digits = phone.Count(char.IsDigit);
        return digits >= 10;
    }
}