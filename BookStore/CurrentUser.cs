namespace BookStore
{
    // Сведения о текущем пользователе.
    // Заполняется при успешном входе (Db.LoginUser),
    // читается из всех форм проекта.
    public static class CurrentUser
    {
        public static int Id { get; set; }          // идентификатор из таблицы Users
        public static string Login { get; set; } = "";
        public static string Name { get; set; } = "";
        public static bool IsAdmin { get; set; }

        // Роль пользователя: "admin" или "user".
        // Дублирует IsAdmin для совместимости со старым кодом форм.
        public static string Role => IsAdmin ? "admin" : "user";

        // Сброс при выходе из учётной записи
        public static void Clear()
        {
            Id = 0;
            Login = "";
            Name = "";
            IsAdmin = false;
        }
    }
}
