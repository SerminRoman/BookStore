using System;
using System.Data;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace BookStore
{
    public class ProfileForm : Form
    {
        readonly PictureBox picAvatar = new()
        {
            Left = 15,
            Top = 15,
            Width = 90,
            Height = 90,
            SizeMode = PictureBoxSizeMode.Zoom,
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.FromArgb(48, 48, 56)
        };
        readonly TextBox txtDisplayName = new() { Left = 190, Top = 40, Width = 230 };
        readonly TextBox txtAbout = new() { Left = 190, Top = 115, Width = 230, Height = 70, Multiline = true, ScrollBars = ScrollBars.Vertical };
        readonly TextBox txtOldPass = new() { Left = 10, Top = 44, Width = 250, UseSystemPasswordChar = true };
        readonly TextBox txtNewPass = new() { Left = 10, Top = 92, Width = 250, UseSystemPasswordChar = true };
        readonly TextBox txtNewPass2 = new() { Left = 10, Top = 140, Width = 250, UseSystemPasswordChar = true };
        readonly Button btnBrowse = new() { Text = "Загрузить фото", Left = 15, Top = 110, Width = 90, Height = 25 };
        readonly Button btnSave = new() { Text = "Сохранить профиль", Left = 190, Top = 195, Width = 230 };
        readonly Button btnChangePass = new() { Text = "Изменить пароль", Left = 10, Top = 180, Width = 250 };

        string avatarPath = "";   // путь к сохранённому фото

        public ProfileForm()
        {
            Text = "Профиль";
            ClientSize = new Size(765, 265);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            Controls.Add(picAvatar);
            Controls.Add(btnBrowse);
            Controls.Add(new Label { Text = $"Логин: {CurrentUser.Login}", Left = 190, Top = 15, AutoSize = true });
            Controls.Add(new Label { Text = "Имя:", Left = 140, Top = 43, AutoSize = true });
            Controls.Add(new Label { Text = "Коротко обо мне:", Left = 190, Top = 96, AutoSize = true });
            Controls.Add(txtDisplayName);
            Controls.Add(txtAbout);
            Controls.Add(btnSave);

            var gbPass = new GroupBox
            {
                Text = "Смена пароля",
                Left = 460,
                Top = 15,
                Width = 290,
                Height = 220
            };
            gbPass.Controls.Add(new Label { Text = "Старый пароль:", Left = 10, Top = 22, AutoSize = true });
            gbPass.Controls.Add(new Label { Text = "Новый пароль:", Left = 10, Top = 70, AutoSize = true });
            gbPass.Controls.Add(new Label { Text = "Повторите:", Left = 10, Top = 118, AutoSize = true });
            gbPass.Controls.Add(txtOldPass);
            gbPass.Controls.Add(txtNewPass);
            gbPass.Controls.Add(txtNewPass2);
            gbPass.Controls.Add(btnChangePass);
            Controls.Add(gbPass);

            Load += (s, e) => LoadProfile();

            btnBrowse.Click += (s, e) => BrowseAvatar();
            btnSave.Click += (s, e) => SaveProfile();
            btnChangePass.Click += (s, e) => ChangePass();

            Theme.Apply(this);
        }

        // Безопасное чтение значения из строки: возвращает "" и для null, и для отсутствующей колонки
        static string Field(DataRow row, params string[] names)
        {
            foreach (string n in names)
                if (row.Table.Columns.Contains(n))
                    return row[n]?.ToString() ?? "";
            return "";
        }

        // Загрузка изображения без блокировки файла и без проблем с потоком
        static Image LoadImageSafe(string path)
        {
            try
            {
                // Копируем байты в MemoryStream: картинка живёт независимо от файла на диске
                return Image.FromStream(new MemoryStream(File.ReadAllBytes(path)));
            }
            catch { return null; }
        }

        void LoadProfile()
        {
            DataRow row = Db.GetProfile(CurrentUser.Id);
            if (row == null) return;

            // Новые имена колонок — Name и AboutMe; старые (DisplayName, About)
            // поддержаны на случай, если миграция ещё не сработала
            txtDisplayName.Text = Field(row, "Name", "DisplayName");
            txtAbout.Text = Field(row, "AboutMe", "About");
            avatarPath = Field(row, "AvatarPath");

            if (avatarPath.Length > 0 && File.Exists(avatarPath))
            {
                var old = picAvatar.Image;
                picAvatar.Image = LoadImageSafe(avatarPath);
                old?.Dispose();
            }
        }

        void BrowseAvatar()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Выберите фото профиля",
                Filter = "Изображения (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            try
            {
                // Копируем файл в папку приложения, чтобы он не исчез при переносе оригинала
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "avatars");
                Directory.CreateDirectory(dir);
                string dest = Path.Combine(dir, $"avatar_{CurrentUser.Id}{Path.GetExtension(dlg.FileName)}");
                File.Copy(dlg.FileName, dest, overwrite: true);

                var old = picAvatar.Image;
                picAvatar.Image = LoadImageSafe(dest);
                old?.Dispose();

                avatarPath = dest;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось загрузить изображение: " + ex.Message);
            }
        }

        void SaveProfile()
        {
            Db.UpdateProfile(CurrentUser.Id, txtDisplayName.Text.Trim(), txtAbout.Text.Trim(), avatarPath);
            MessageBox.Show("Профиль сохранён.");
        }

        private void InitializeComponent()
        {

        }

        void ChangePass()
        {
            if (txtNewPass.Text.Length == 0)
            { MessageBox.Show("Введите новый пароль."); return; }
            if (txtNewPass.Text != txtNewPass2.Text)
            { MessageBox.Show("Новые пароли не совпадают."); return; }

            // Перегрузка с проверкой старого пароля — она в Db.cs
            if (Db.ChangePassword(CurrentUser.Id, txtOldPass.Text, txtNewPass.Text))
            {
                MessageBox.Show("Пароль изменён.");
                txtOldPass.Text = txtNewPass.Text = txtNewPass2.Text = "";
            }
            else
                MessageBox.Show("Старый пароль указан неверно.");
        }
    }
}
