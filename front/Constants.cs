namespace front
{
    public static class Constants
    {
        public const string DatabaseFilename = "clinic.db3";
        
        //Enum с параметрами открытия БД.
        //1. Чтение и запись
        //2. Создание файла БД при его отсутствии
        //3. Запрос на режим совместного исп. кэша между подключениями
        public const SQLite.SQLiteOpenFlags Flags =
            SQLite.SQLiteOpenFlags.ReadWrite |
            SQLite.SQLiteOpenFlags.Create |
            SQLite.SQLiteOpenFlags.SharedCache;

        public static string DatabasePath => Path.Combine(FileSystem.AppDataDirectory, DatabaseFilename);
    }
}
