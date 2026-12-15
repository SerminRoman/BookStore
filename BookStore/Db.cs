using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BookStore
{
    public static class Db
    {
        static readonly string connectionString =
            ConfigurationManager.ConnectionStrings["StoreDb"] != null
                ? ConfigurationManager.ConnectionStrings["StoreDb"].ConnectionString
                : "Data Source=store.db;Version=3;";

        static SQLiteConnection Open()
        {
            var conn = new SQLiteConnection(connectionString);
            conn.Open();
            return conn;
        }

        // Безопасное чтение значения ячейки: null и DBNull превращаются в ""
        static string Str(object value) =>
            value == null || value == DBNull.Value ? "" : value.ToString();

        // ============================================================
        //  ИНИЦИАЛИЗАЦИЯ
        // ============================================================

        public static void Init()
        {
            using var conn = Open();

            // Пользователи (с колонками блокировки)
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"CREATE TABLE IF NOT EXISTS Users (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Login TEXT UNIQUE NOT NULL,
                    PasswordHash TEXT NOT NULL,
                    Name TEXT,
                    AboutMe TEXT,
                    AvatarPath TEXT,
                    IsAdmin INTEGER DEFAULT 0,
                    IsBlocked INTEGER DEFAULT 0,
                    BlockedUntil TEXT)";
                cmd.ExecuteNonQuery();
            }

            // Книги (с колонкой обложки)
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"CREATE TABLE IF NOT EXISTS Books (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Название TEXT,
                    Автор TEXT,
                    Жанр TEXT,
                    Цена REAL,
                    [В наличии] INTEGER,
                    Теги TEXT,
                    Описание TEXT,
                    CoverPath TEXT)";
                cmd.ExecuteNonQuery();
            }

            // Предзаказы
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"CREATE TABLE IF NOT EXISTS Preorders (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    UserId INTEGER,
                    BookId INTEGER,
                    CreatedAt TEXT,
                    Status TEXT)";
                cmd.ExecuteNonQuery();
            }

            // Первый пользователь становится администратором
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT COUNT(*) FROM Users";
                long count = Convert.ToInt64(cmd.ExecuteScalar());
                if (count == 0)
                {
                    cmd.CommandText = @"INSERT INTO Users (Login, PasswordHash, Name, IsAdmin)
                                        VALUES ('admin', @p, 'Администратор', 1)";
                    cmd.Parameters.AddWithValue("@p", Hash("admin")); // смените пароль!
                    cmd.ExecuteNonQuery();
                }
            }

            // Миграции: колонки профиля, блокировки, статусы предзаказов (пункт 7)
            EnsureProfileColumns();
            EnsureUserColumns();
            EnsurePreorderStatus();
        }

        // ============================================================
        //  МИГРАЦИИ
        // ============================================================

        // Приводит старые имена колонок профиля к новым (Name, AboutMe)
        static void EnsureProfileColumns()
        {
            try
            {
                using var conn = Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "ALTER TABLE Users RENAME COLUMN DisplayName TO Name";
                cmd.ExecuteNonQuery();
            }
            catch { /* колонки с таким именем нет — норм */ }

            try
            {
                using var conn2 = Open();
                using var cmd2 = conn2.CreateCommand();
                cmd2.CommandText = "ALTER TABLE Users RENAME COLUMN About TO AboutMe";
                cmd2.ExecuteNonQuery();
            }
            catch { /* колонки с таким именем нет — норм */ }
        }

        // Добавляет колонки блокировки в старые базы
        static void EnsureUserColumns()
        {
            try
            {
                using var conn = Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "ALTER TABLE Users ADD COLUMN IsBlocked INTEGER DEFAULT 0";
                cmd.ExecuteNonQuery();
            }
            catch { /* колонка уже существует */ }

            try
            {
                using var conn2 = Open();
                using var cmd2 = conn2.CreateCommand();
                cmd2.CommandText = "ALTER TABLE Users ADD COLUMN BlockedUntil TEXT";
                cmd2.ExecuteNonQuery();
            }
            catch { /* колонка уже существует */ }
        }

        // ============================================================
        //  СТАТУСЫ ПРЕДЗАКАЗОВ (ПУНКТ 7) И ОТМЕНА
        // ============================================================

        public static void EnsurePreorderStatus()
        {
            try
            {
                using var conn = Open();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "ALTER TABLE Preorders ADD COLUMN Status TEXT";
                cmd.ExecuteNonQuery();
            }
            catch { /* колонка уже существует */ }

            using (var conn2 = Open())
            using (var cmd2 = conn2.CreateCommand())
            {
                cmd2.CommandText = "UPDATE Preorders SET Status = 'new' WHERE Status IS NULL OR Status = ''";
                cmd2.ExecuteNonQuery();
            }
        }

        // Предзаказы текущего пользователя со статусами
        public static DataTable GetPreorders()
        {
            var table = new DataTable();
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT p.Id,
                                       b.Название AS Книга,
                                       b.Автор    AS Автор,
                                       p.CreatedAt AS Дата,
                                       COALESCE(p.Status, 'new') AS Статус
                                FROM Preorders p
                                LEFT JOIN Books b ON b.Id = p.BookId
                                WHERE p.UserId = @uid
                                ORDER BY p.Id DESC";
            cmd.Parameters.AddWithValue("@uid", CurrentUser.Id);
            table.Load(cmd.ExecuteReader());
            return table;
        }

        // Смена статуса предзаказа (для администратора)
        public static void SetPreorderStatus(int preorderId, string status)
        {
            var allowed = new[] { "new", "processing", "done", "cancelled" };
            if (!allowed.Contains(status)) return;

            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE Preorders SET Status = @st WHERE Id = @id";
            cmd.Parameters.AddWithValue("@st", status);
            cmd.Parameters.AddWithValue("@id", preorderId);
            cmd.ExecuteNonQuery();
        }

        // Отмена предзаказа пользователем.
        // Возвращает false, если предзаказ не найден, чужой
        // или уже обрабатывается/выполнен — отменить его нельзя.
        public static bool CancelPreorder(int preorderId, int userId)
        {
            using var conn = Open();

            int ownerId;
            string status;

            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT UserId, COALESCE(Status, 'new') FROM Preorders WHERE Id = @id";
                cmd.Parameters.AddWithValue("@id", preorderId);
                using var r = cmd.ExecuteReader();
                if (!r.Read()) return false;

                ownerId = Convert.ToInt32(r[0]);
                status = r[1].ToString();
            }

            // Отменять можно только свой предзаказ и только до обработки
            if (ownerId != userId || status == "processing" || status == "done")
                return false;

            using var upd = conn.CreateCommand();
            upd.CommandText = "UPDATE Preorders SET Status = 'cancelled' WHERE Id = @id";
            upd.Parameters.AddWithValue("@id", preorderId);
            upd.ExecuteNonQuery();
            return true;
        }

        // ============================================================
        //  ЖАНРЫ И ФИЛЬТРОВАННЫЙ ПОИСК (ПУНКТ 7)
        // ============================================================

        public static DataTable GetGenres()
        {
            var table = new DataTable();
            table.Columns.Add("Жанр");
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT DISTINCT Жанр FROM Books WHERE Жанр IS NOT NULL AND Жанр <> '' ORDER BY Жанр";
            using var r = cmd.ExecuteReader();
            while (r.Read()) table.Rows.Add(r.GetString(0));
            return table;
        }

        // Поиск с фильтрами: текст (название, автор, жанр, теги), жанр, теги через запятую
        public static DataTable SearchBooks(string search, string genre = null, string tags = null)
        {
            var table = new DataTable();
            using var conn = Open();
            using var cmd = conn.CreateCommand();

            string sql = @"SELECT Id, Название, Автор, Жанр, Цена, [В наличии], Теги, CoverPath
                           FROM Books WHERE 1=1";

            if (!string.IsNullOrWhiteSpace(search))
            {
                sql += " AND (Название LIKE @s OR Автор LIKE @s OR Жанр LIKE @s OR Теги LIKE @s)";
                cmd.Parameters.AddWithValue("@s", "%" + search.Trim() + "%");
            }

            if (!string.IsNullOrWhiteSpace(genre))
            {
                sql += " AND Жанр = @g";
                cmd.Parameters.AddWithValue("@g", genre);
            }

            // Каждый тег из списка ищем отдельным условием — условия складываются
            if (!string.IsNullOrWhiteSpace(tags))
            {
                var parts = tags.Split(',', StringSplitOptions.RemoveEmptyEntries)
                                .Select(t => t.Trim())
                                .Where(t => t.Length > 0).ToList();
                for (int i = 0; i < parts.Count; i++)
                {
                    sql += $" AND Теги LIKE @t{i}";
                    cmd.Parameters.AddWithValue("@t" + i, "%" + parts[i] + "%");
                }
            }

            cmd.CommandText = sql;
            table.Load(cmd.ExecuteReader());

            // CoverPath виден только администраторам
            if (!CurrentUser.IsAdmin && table.Columns.Contains("CoverPath"))
                table.Columns.Remove("CoverPath");

            return table;
        }

        public static string GetDescription(int bookId)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Описание FROM Books WHERE Id = @id";
            cmd.Parameters.AddWithValue("@id", bookId);
            var result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? "" : result.ToString();
        }

        // Одна книга целиком (для окна редактирования — доступно только админам,
        // поэтому колонка CoverPath здесь нужна всегда)
        public static DataRow GetBook(int id)
        {
            var table = new DataTable();
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT Id, Название, Автор, Жанр, Цена, [В наличии], Теги, Описание, CoverPath
                                FROM Books WHERE Id = @id";
            cmd.Parameters.AddWithValue("@id", id);
            table.Load(cmd.ExecuteReader());
            return table.Rows.Count > 0 ? table.Rows[0] : null;
        }

        // Путь к обложке одной книги (для карточек каталога).
        // Колонка CoverPath в общих таблицах остаётся только администраторам.
        public static string GetCoverPath(int bookId)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT CoverPath FROM Books WHERE Id = @id";
            cmd.Parameters.AddWithValue("@id", bookId);
            var result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? "" : result.ToString();
        }

        // Оформление предзаказа
        public static void MakePreorder(int bookId)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"INSERT INTO Preorders (UserId, BookId, CreatedAt, Status)
                                VALUES (@u, @b, @d, 'new')";
            cmd.Parameters.AddWithValue("@u", CurrentUser.Id);
            cmd.Parameters.AddWithValue("@b", bookId);
            cmd.Parameters.AddWithValue("@d", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            cmd.ExecuteNonQuery();
        }

        // ============================================================
        //  ИМПОРТ / ЭКСПОРТ КАТАЛОГА (ПУНКТ 1)
        //  Формат CSV с разделителем «;», поля в кавычках:
        //  "Название";"Автор";"Жанр";"Цена";"Кол-во";"Теги";"Описание"
        // ============================================================

        public static int ExportBooks(string path)
        {
            DataTable books = GetAllBooks();
            var sb = new StringBuilder();
            sb.AppendLine("\"Название\";\"Автор\";\"Жанр\";\"Цена\";\"Кол-во\";\"Теги\";\"Описание\"");

            foreach (DataRow r in books.Rows)
            {
                double price = 0;
                if (r.Table.Columns.Contains("Цена") && r["Цена"] != DBNull.Value)
                    price = Convert.ToDouble(r["Цена"]);

                int stock = 0;
                if (r.Table.Columns.Contains("В наличии") && r["В наличии"] != DBNull.Value)
                    stock = Convert.ToInt32(r["В наличии"]);

                string[] fields =
                {
                    Str(r["Название"]), Str(r["Автор"]), Str(r["Жанр"]),
                    price.ToString(CultureInfo.InvariantCulture),
                    stock.ToString(), Str(r["Теги"]), Str(r["Описание"])
                };

                // Каждое поле в кавычках, внутренние кавычки удваиваем
                for (int i = 0; i < fields.Length; i++)
                    fields[i] = "\"" + fields[i].Replace("\"", "\"\"") + "\"";

                sb.AppendLine(string.Join(";", fields));
            }

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            return books.Rows.Count;
        }

        // Разбор строки CSV с учётом кавычек
        static string[] SplitCsvLine(string line, char sep = ';')
        {
            var result = new List<string>();
            var sb = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    { sb.Append('"'); i++; }
                    else
                        inQuotes = !inQuotes;
                }
                else if (c == sep && !inQuotes)
                {
                    result.Add(sb.ToString());
                    sb.Clear();
                }
                else
                    sb.Append(c);
            }
            result.Add(sb.ToString());
            return result.ToArray();
        }

        // Импорт: добавляет книги, возвращает число добавленных.
        // Строка-заголовок и пустые названия пропускаются.
        public static int ImportBooks(string path)
        {
            int added = 0;

            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;

                string[] p = SplitCsvLine(line);
                if (p.Length >= 7 && p[0].Trim() == "Название") continue; // заголовок
                if (p.Length < 2) continue;

                string title = p[0].Trim();
                if (title.Length == 0) continue;

                string author = p[1].Trim();
                string genre = p.Length > 2 ? p[2].Trim() : "";
                double price = p.Length > 3 &&
                    double.TryParse(p[3].Trim().Replace(',', '.'), NumberStyles.Any,
                        CultureInfo.InvariantCulture, out double pr) ? pr : 0;
                int stock = p.Length > 4 && int.TryParse(p[4].Trim(), out int st) ? st : 0;
                string tags = p.Length > 5 ? p[5].Trim() : "";
                string desc = p.Length > 6 ? p[6].Trim() : "";

                AddBook(title, author, genre, price, stock, tags, desc);
                added++;
            }

            return added;
        }

        // ============================================================
        //  ПОЛЬЗОВАТЕЛИ
        // ============================================================

        static string Hash(string password)
        {
            using var sha = SHA256.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password));
            return Convert.ToHexString(bytes);
        }

        // Вход без текста ошибки (совместимость со старыми вызовами)
        public static bool LoginUser(string login, string password)
            => LoginUser(login, password, out _);

        // Вход с текстом ошибки: блокировки сообщают свою причину
        public static bool LoginUser(string login, string password, out string error)
        {
            error = null;

            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT Id, Login, Name, IsAdmin, IsBlocked, BlockedUntil
                                FROM Users WHERE Login = @l AND PasswordHash = @p";
            cmd.Parameters.AddWithValue("@l", login);
            cmd.Parameters.AddWithValue("@p", Hash(password));

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                error = "Неверный логин или пароль.";
                return false;
            }

            int id = r.GetInt32(0);

            // Проверка блокировки
            if (Convert.ToInt32(r["IsBlocked"]) == 1)
            {
                string until = Str(r["BlockedUntil"]);

                if (string.IsNullOrEmpty(until) || until == "forever")
                {
                    error = "Аккаунт заблокирован навсегда.";
                    return false;
                }

                if (DateTime.TryParse(until, out DateTime untilDate))
                {
                    if (untilDate > DateTime.Now)
                    {
                        error = $"Аккаунт заблокирован до {untilDate:dd.MM.yyyy HH:mm}.";
                        return false;
                    }

                    // Срок вышел — снимаем блокировку и пускаем
                    UnblockUser(id);
                }
                else
                {
                    error = "Аккаунт заблокирован.";
                    return false;
                }
            }

            CurrentUser.Id = id;
            CurrentUser.Login = r.GetString(1);
            CurrentUser.Name = r.IsDBNull(2) ? login : r.GetString(2);
            CurrentUser.IsAdmin = r.GetInt32(3) != 0;
            return true;
        }

        public static bool RegisterUser(string login, string password, string name)
        {
            using var conn = Open();

            using (var check = conn.CreateCommand())
            {
                check.CommandText = "SELECT COUNT(*) FROM Users WHERE Login = @l";
                check.Parameters.AddWithValue("@l", login);
                if (Convert.ToInt64(check.ExecuteScalar()) > 0) return false;
            }

            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"INSERT INTO Users (Login, PasswordHash, Name, IsAdmin)
                                VALUES (@l, @p, @n, 0)";
            cmd.Parameters.AddWithValue("@l", login);
            cmd.Parameters.AddWithValue("@p", Hash(password));
            cmd.Parameters.AddWithValue("@n", name);
            cmd.ExecuteNonQuery();
            return true;
        }

        // ============================================================
        //  УПРАВЛЕНИЕ ПОЛЬЗОВАТЕЛЯМИ (ПУНКТЫ 2 И 3)
        // ============================================================

        // Список всех пользователей. Id, IsAdmin и IsBlocked скрытые служебные колонки.
        public static DataTable GetUsers()
        {
            var table = new DataTable();
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT Id,
                                       Login AS Логин,
                                       COALESCE(Name, '') AS Имя,
                                       IsAdmin,
                                       CASE WHEN IsBlocked = 1 THEN
                                           CASE WHEN COALESCE(BlockedUntil, '') = '' OR BlockedUntil = 'forever'
                                                THEN 'заблокирован навсегда'
                                                ELSE 'заблокирован до ' || BlockedUntil END
                                           ELSE 'активен' END AS Статус,
                                       IsBlocked
                                FROM Users
                                ORDER BY Login";
            table.Load(cmd.ExecuteReader());
            return table;
        }

        // Выдача или снятие прав администратора
        public static void SetUserAdmin(int userId, bool isAdmin)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE Users SET IsAdmin = @a WHERE Id = @id";
            cmd.Parameters.AddWithValue("@a", isAdmin ? 1 : 0);
            cmd.Parameters.AddWithValue("@id", userId);
            cmd.ExecuteNonQuery();
        }

        // Блокировка: until = "forever" или дата "yyyy-MM-dd HH:mm".
        // Себя заблокировать нельзя — чтобы не потерять доступ к админ-панели.
        public static void BlockUser(int userId, string until)
        {
            if (userId == CurrentUser.Id) return;

            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE Users SET IsBlocked = 1, BlockedUntil = @u WHERE Id = @id";
            cmd.Parameters.AddWithValue("@u", until);
            cmd.Parameters.AddWithValue("@id", userId);
            cmd.ExecuteNonQuery();
        }

        public static void UnblockUser(int userId)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE Users SET IsBlocked = 0, BlockedUntil = NULL WHERE Id = @id";
            cmd.Parameters.AddWithValue("@id", userId);
            cmd.ExecuteNonQuery();
        }

        // Профиль: чтение и обновление данных пользователя
        public static DataRow GetUser(int userId)
        {
            var table = new DataTable();
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, Login, Name, AboutMe, AvatarPath FROM Users WHERE Id = @id";
            cmd.Parameters.AddWithValue("@id", userId);
            table.Load(cmd.ExecuteReader());
            return table.Rows.Count > 0 ? table.Rows[0] : null;
        }

        public static void UpdateProfile(int userId, string name, string aboutMe, string avatarPath)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"UPDATE Users SET Name = @n, AboutMe = @a, AvatarPath = @av WHERE Id = @id";
            cmd.Parameters.AddWithValue("@n", name);
            cmd.Parameters.AddWithValue("@a", (object)aboutMe ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@av", (object)avatarPath ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@id", userId);
            cmd.ExecuteNonQuery();
        }

        // Смена пароля без проверки старого (админские сценарии)
        public static void ChangePassword(int userId, string newPassword)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE Users SET PasswordHash = @p WHERE Id = @id";
            cmd.Parameters.AddWithValue("@p", Hash(newPassword));
            cmd.Parameters.AddWithValue("@id", userId);
            cmd.ExecuteNonQuery();
        }

        // Смена пароля с проверкой старого (для профиля)
        public static bool ChangePassword(int userId, string oldPassword, string newPassword)
        {
            using var conn = Open();
            using (var check = conn.CreateCommand())
            {
                check.CommandText = "SELECT COUNT(*) FROM Users WHERE Id = @id AND PasswordHash = @p";
                check.Parameters.AddWithValue("@id", userId);
                check.Parameters.AddWithValue("@p", Hash(oldPassword));
                if (Convert.ToInt64(check.ExecuteScalar()) == 0) return false;
            }

            ChangePassword(userId, newPassword);
            return true;
        }

        // ============================================================
        //  АДМИН: УПРАВЛЕНИЕ КНИГАМИ
        // ============================================================

        public static DataTable GetAllBooks()
        {
            var table = new DataTable();
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT Id, Название, Автор, Жанр, Цена, [В наличии], Теги, Описание, CoverPath
                                FROM Books ORDER BY Id";
            table.Load(cmd.ExecuteReader());

            // CoverPath виден только администраторам
            if (!CurrentUser.IsAdmin && table.Columns.Contains("CoverPath"))
                table.Columns.Remove("CoverPath");

            return table;
        }

        public static void AddBook(string title, string author, string genre,
            double price, int stock, string tags, string description,
            string coverPath = null)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"INSERT INTO Books (Название, Автор, Жанр, Цена, [В наличии], Теги, Описание, CoverPath)
                                VALUES (@t, @a, @g, @p, @s, @tags, @d, @c)";
            cmd.Parameters.AddWithValue("@t", title);
            cmd.Parameters.AddWithValue("@a", author);
            cmd.Parameters.AddWithValue("@g", (object)genre ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@p", price);
            cmd.Parameters.AddWithValue("@s", stock);
            cmd.Parameters.AddWithValue("@tags", (object)tags ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@d", (object)description ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@c", (object)coverPath ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }

        public static void UpdateBook(int id, string title, string author, string genre,
            double price, int stock, string tags, string description,
            string coverPath = null)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();

            // Если обложка не передана — не затираем прежнюю
            if (coverPath == null)
                cmd.CommandText = @"UPDATE Books SET Название = @t, Автор = @a, Жанр = @g,
                                    Цена = @p, [В наличии] = @s, Теги = @tags, Описание = @d
                                    WHERE Id = @id";
            else
                cmd.CommandText = @"UPDATE Books SET Название = @t, Автор = @a, Жанр = @g,
                                    Цена = @p, [В наличии] = @s, Теги = @tags, Описание = @d, CoverPath = @c
                                    WHERE Id = @id";

            cmd.Parameters.AddWithValue("@t", title);
            cmd.Parameters.AddWithValue("@a", author);
            cmd.Parameters.AddWithValue("@g", (object)genre ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@p", price);
            cmd.Parameters.AddWithValue("@s", stock);
            cmd.Parameters.AddWithValue("@tags", (object)tags ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@d", (object)description ?? DBNull.Value);
            if (coverPath != null)
                cmd.Parameters.AddWithValue("@c", coverPath);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
        }

        public static void DeleteBook(int id)
        {
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM Books WHERE Id = @id";
            cmd.Parameters.AddWithValue("@id", id);
            cmd.ExecuteNonQuery();
        }

        // ============================================================
        //  СОВМЕСТИМОСТЬ СО СТАРЫМ КОДОМ ФОРМ
        // ============================================================

        public static bool TryLogin(string login, string password)
            => LoginUser(login, password);

        public static bool Register(string login, string password, string name = null)
            => RegisterUser(login, password, name ?? login);

        public static DataRow GetProfile(int userId)
            => GetUser(userId);

        public static DataRow GetProfile(string login)
        {
            var table = new DataTable();
            using var conn = Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Id, Login, Name, AboutMe, AvatarPath FROM Users WHERE Login = @l";
            cmd.Parameters.AddWithValue("@l", login);
            table.Load(cmd.ExecuteReader());
            return table.Rows.Count > 0 ? table.Rows[0] : null;
        }

        public static DataTable GetBooks()
            => GetAllBooks();

        public static DataTable GetBooks(string search)
            => SearchBooks(search);
    }
}
