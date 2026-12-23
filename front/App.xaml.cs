using front.Views;

namespace front;

public partial class App : Application
{
    //DI предоставляет классу экземлпяр dbservice, тк. он зарегистрирован в MauiProgramm.cs
    private readonly DatabaseService _db;
    public App(DatabaseService db)
    {
        InitializeComponent();
        _db = db;
        
        MainPage = new NavigationPage(new LoadingPage(_db))
        {
            BarBackgroundColor = Color.FromArgb("#2E86DE"),
            BarTextColor = Colors.White
        };
    }
}