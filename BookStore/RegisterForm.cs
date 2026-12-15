using System;
using System.Drawing;
using System.Windows.Forms;

namespace BookStore
{
    // Регистрация создаёт пользователя с ролью "user".
    // Администратор создаётся автоматически (admin / admin).
    public class RegisterForm : Form
    {
        readonly TextBox txtLogin = new() { Left = 130, Top = 22, Width = 200 };
        readonly TextBox txtPassword = new() { Left = 130, Top = 57, Width = 200, UseSystemPasswordChar = true };
        readonly TextBox txtConfirm = new() { Left = 130, Top = 92, Width = 200, UseSystemPasswordChar = true };
        readonly Button btnOk = new() { Text = "Зарегистрироваться", Left = 130, Top = 132, Width = 200 };

        private void InitializeComponent()
        {

        }

        public RegisterForm()
        {
            Text = "Регистрация";
            ClientSize = new Size(370, 180);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            Controls.Add(new Label { Text = "Логин:", Left = 40, Top = 25, AutoSize = true });
            Controls.Add(new Label { Text = "Пароль:", Left = 40, Top = 60, AutoSize = true });
            Controls.Add(new Label { Text = "Повтор пароля:", Left = 10, Top = 95, AutoSize = true });
            Controls.AddRange(new Control[] { txtLogin, txtPassword, txtConfirm, btnOk });

            btnOk.Click += (s, e) =>
            {
                string login = txtLogin.Text.Trim();
                if (login.Length == 0 || txtPassword.Text.Length == 0)
                { MessageBox.Show("Заполните логин и пароль."); return; }
                if (txtPassword.Text != txtConfirm.Text)
                { MessageBox.Show("Пароли не совпадают."); return; }

                if (Db.Register(login, txtPassword.Text))
                {
                    MessageBox.Show("Регистрация выполнена. Теперь вы можете войти.");
                    Close();
                }
                else
                    MessageBox.Show("Такой логин уже занят.");
            };

            Theme.Apply(this);
        }
    }
}
