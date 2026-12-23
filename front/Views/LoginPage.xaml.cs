
namespace front.Views;

public partial class LoginPage : ContentPage
{
    private readonly DatabaseService _db;
    private readonly AuthService _auth;

    public LoginPage(DatabaseService db, AuthService auth)
    {
        InitializeComponent();

        _db = db;
        _auth = auth;

    }

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        if (!LoginButton.IsEnabled) return;
        var login = LoginEntry.Text?.Trim() ?? "";
        var pwd = PasswordEntry.Text ?? "";

        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(pwd))
        {
            ShowError("Заполните все поля");
            return;
        }

        LoginButton.IsEnabled = false;
        Busy.IsRunning = true;
        Busy.IsVisible = true;
        ErrorLabel.IsVisible = false;

        try
        {
            var user = await _db.GetUserByLoginAsync(login);

            if (user == null || !await Task.Run(() => PasswordService.Verify(pwd, user.PasswordHash)))
            {
                ShowError("Неверный логин или пароль");
                return;
            }

            _auth.SetUser(user);

            await Navigation.PushAsync(AppServices.Get<MainPage>());
            Navigation.RemovePage(this);
        }
        catch (InvalidOperationException ex) { ShowError(ex.Message); }
        catch (Exception) { ShowError("Не удалось выполнить операцию. Попробуйте ещё раз."); }
        finally
        {
            LoginButton.IsEnabled = true;
            Busy.IsRunning = false;
            Busy.IsVisible = false;
        }
    }
    private async void OnRegisterClicked(object sender, EventArgs e)
    {
        await Navigation.PushAsync(AppServices.Get<RegisterPage>());
    }
    private void ShowError(string msg)
    {
        ErrorLabel.Text = msg;
        ErrorLabel.IsVisible = true;
    }
}