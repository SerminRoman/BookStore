using System;
using System.Windows.Forms;

namespace BookStore
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Db.Init();                          // база и стартовые данные

            // Применяем сохранённые настройки до открытия первого окна
            var settings = AppSettings.Load();
            Theme.Scale = settings.Scale;
            Theme.SetTheme(settings.ThemeName, settings.CustomColorHex);

            Application.Run(new LoginForm());
        }
    }
}
