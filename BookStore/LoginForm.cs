using System;
using System.Drawing;
using System.Windows.Forms;

namespace BookStore
{
    public class LoginForm : Form
    {
        readonly Label lblLogin = new() { Text = "Логин:", Left = 30, Top = 25, AutoSize = true };
        readonly Label lblPass = new() { Text = "Пароль:", Left = 30, Top = 60, AutoSize = true };
        readonly TextBox txtLogin = new() { Left = 120, Top = 22, Width = 200 };
        readonly TextBox txtPassword = new() { Left = 120, Top = 57, Width = 200, UseSystemPasswordChar = true };
        readonly Button btnLogin = new() { Text = "Войти", Left = 120, Top = 100, Width = 95 };
        readonly Button btnRegister = new() { Text = "Регистрация", Left = 225, Top = 100, Width = 95 };

        private void InitializeComponent()
        {

        }

        public LoginForm()
        {
            Text = "Книжный магазин — вход";
            ClientSize = new Size(370, 155);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            Controls.AddRange(new Control[] { lblLogin, txtLogin, lblPass, txtPassword, btnLogin, btnRegister });

            btnLogin.Click += (s, e) =>
            {
                string login = txtLogin.Text.Trim();

                // LoginUser сам заполняет CurrentUser: Id, Login, Name, IsAdmin
                if (Db.LoginUser(login, txtPassword.Text))
                {
                    var catalog = new CatalogForm();
                    catalog.FormClosed += (s2, e2) => Close();
                    Hide();
                    catalog.Show();
                }
                else
                    MessageBox.Show("Неверный логин или пароль.", "Ошибка");
            };

            btnRegister.Click += (s, e) => new RegisterForm().ShowDialog();

            Theme.Apply(this);
        }
    }
}
