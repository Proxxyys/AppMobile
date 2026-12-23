using System.Net.Mail;

namespace front.Views;

public partial class RegisterPage : ContentPage
{
    private readonly DatabaseService _db;
    private readonly AuthService _auth;
    public RegisterPage(DatabaseService db, AuthService auth)
    {
        InitializeComponent();

        _db = db;
        _auth = auth;

    }

    private async void OnRegisterClicked(object sender, EventArgs e)
    {
        if (!RegisterButton.IsEnabled) return;
        var login = LoginEntry.Text?.Trim() ?? "";
        var pwd = PasswordEntry.Text ?? "";
        var confirm = ConfirmEntry.Text ?? "";
        var fio = FullNameEntry.Text?.Trim() ?? "";
        var phone = PhoneEntry.Text?.Trim() ?? "";
        var email = EmailEntry.Text?.Trim() ?? "";

        // Обязательные поля
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(pwd) || string.IsNullOrWhiteSpace(fio))
        {
            ShowError("Заполните обязательные поля");
            return;
        }

        if (pwd != confirm)
        {
            ShowError("Пароли не совпадают");
            return;
        }

        //Необязательные поля, но если заполнены проверка формата
        if (!string.IsNullOrWhiteSpace(email) && !IsValidEmail(email))
        {
            ShowError("Некорректный email");
            return;
        }

        if (!string.IsNullOrWhiteSpace(phone) && !IsValidPhone(phone))
        {
            ShowError("Некорректный номер телефона");
            return;
        }

        RegisterButton.IsEnabled = false;
        ErrorLabel.IsVisible = false;

        try
        {
            //Проверка уникальности логина
            var existing = await _db.GetUserByLoginAsync(login);
            if (existing != null)
            {
                ShowError("Логин уже занят");
                return;
            }

            //Создаём пользователя
            var newUser = new Models.User
            {
                Login = login,
                PasswordHash = await Task.Run(() => PasswordService.Hash(pwd)),
                FullName = fio,
                Phone = phone,
                Email = email,
                CreatedAt = DateTime.Now
            };

            await _db.SaveUserAsync(newUser);

            // Автоматический вход
            _auth.SetUser(newUser);

            await DisplayAlertAsync("Успех", "Регистрация завершена!", "ОК");

            //Переход на MainPage
            await Navigation.PushAsync(AppServices.Get<MainPage>());

            //Удаляем из стека RegisterPage и LoginPage
            foreach (var page in Navigation.NavigationStack.ToList())
            {
                if (page is not MainPage)
                    Navigation.RemovePage(page);
            }
        }
        catch (InvalidOperationException ex) { ShowError(ex.Message); }
        catch (Exception) { ShowError("Не удалось выполнить операцию. Попробуйте ещё раз."); }
        finally
        {
            RegisterButton.IsEnabled = true;
        }
    }

    private async void OnBackClicked(object sender, EventArgs e)
         => await Navigation.PopAsync();

    private void ShowError(string msg)
    {
        ErrorLabel.Text = msg;
        ErrorLabel.IsVisible = true;
    }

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