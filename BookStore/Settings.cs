using System;
using System.IO;
using Newtonsoft.Json;

namespace BookStore
{
    // Настройки приложения: хранятся в settings.json рядом с программой
    public class AppSettings
    {
        // Тема: "light", "dark", "colorful", "custom"
        public string ThemeName { get; set; } = "dark";

        // Цвет темы (если "custom"), в формате #RRGGBB
        public string CustomColorHex { get; set; } = "#202028";

        // Масштаб интерфейса: 1.0, 1.25, 1.5
        public double Scale { get; set; } = 1.0;

        // Вид каталога: "list", "grid2", "grid3"
        public string CatalogView { get; set; } = "list";

        public static AppSettings Load()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");
            if (!File.Exists(path)) return new AppSettings();

            try
            {
                string json = File.ReadAllText(path);
                return JsonConvert.DeserializeObject<AppSettings>(json) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings(); // при ошибке — настройки по умолчанию
            }
        }

        public void Save()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json");
            string json = JsonConvert.SerializeObject(this, Formatting.Indented);
            File.WriteAllText(path, json);
        }
    }
}
