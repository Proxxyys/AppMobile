using front.Models;

namespace front
{
    public class AuthService
    {
        //Текущий вошедший пользователь. null — никто не вошёл.
        public User? CurrentUser { get; private set; }

        public bool IsLoggedIn => CurrentUser != null;

        //Установить текущего пользователя после успешного входа
        public void SetUser(User user)
        {
            CurrentUser = user;
        }

        //Сбросить пользователя при выходе
        public void Logout()
        {
            CurrentUser = null;
        }
    }
}
