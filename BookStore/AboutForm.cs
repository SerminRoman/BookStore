using System;
using System.Drawing;
using System.Windows.Forms;

namespace BookStore
{
    public class AboutForm : Form
    {
        public AboutForm()
        {
            Text = "О приложении";
            ClientSize = new Size(400, 240);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            var lblTitle = new Label
            {
                Text = "Книжный магазин",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                Left = 20,
                Top = 15,
                AutoSize = true
            };
            var lblVersion = new Label
            {
                Text = "Версия 1.1",
                ForeColor = Color.Gray,
                Left = 20,
                Top = 48,
                AutoSize = true
            };
            var lblText = new Label
            {
                Text = "Настольное приложение для работы с каталогом книг:\nкаталог, поиск, предзаказы, профили пользователей\nи панель администратора.\n\nРазработано на C# (Windows Forms, .NET 8, SQLite).",
                Left = 20,
                Top = 80,
                AutoSize = true
            };

            Controls.AddRange(new Control[] { lblTitle, lblVersion, lblText });
            Theme.Apply(this);
        }

        private void InitializeComponent()
        {

        }
    }
}
