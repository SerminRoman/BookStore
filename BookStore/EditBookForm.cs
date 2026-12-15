using System;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace BookStore
{
    public class EditBookForm : Form
    {
        readonly int bookId;

        readonly TextBox txtTitle = new() { Left = 130, Top = 25, Width = 300 };
        readonly TextBox txtAuthor = new() { Left = 130, Top = 70, Width = 300 };
        readonly TextBox txtGenre = new() { Left = 130, Top = 115, Width = 300 };
        readonly TextBox txtPrice = new() { Left = 130, Top = 160, Width = 140 };
        readonly TextBox txtStock = new() { Left = 290, Top = 160, Width = 140 };
        readonly TextBox txtDesc = new() { Left = 130, Top = 205, Width = 300, Height = 60, Multiline = true, ScrollBars = ScrollBars.Vertical };
        readonly TextBox txtTags = new() { Left = 130, Top = 285, Width = 300 };
        readonly TextBox txtCover = new() { Left = 130, Top = 330, Width = 220, ReadOnly = true };
        readonly Button btnCover = new() { Text = "Выбрать обложку…", Left = 360, Top = 328, Width = 70 };
        readonly Button btnSave = new() { Text = "Сохранить", Left = 130, Top = 370, Width = 145 };
        readonly Button btnCancel = new() { Text = "Отмена", Left = 285, Top = 370, Width = 145 };

        string coverPath = null; // null — обложку не трогаем

        public EditBookForm(int id)
        {
            bookId = id;

            Text = "Редактирование книги";
            ClientSize = new Size(450, 420);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            Controls.Add(new Label { Text = "Название:", Left = 12, Top = 27, AutoSize = true });
            Controls.Add(new Label { Text = "Автор:", Left = 12, Top = 72, AutoSize = true });
            Controls.Add(new Label { Text = "Жанр:", Left = 12, Top = 117, AutoSize = true });
            Controls.Add(new Label { Text = "Цена / Кол-во:", Left = 12, Top = 162, AutoSize = true });
            Controls.Add(new Label { Text = "Описание:", Left = 12, Top = 207, AutoSize = true });
            Controls.Add(new Label { Text = "Теги:", Left = 12, Top = 287, AutoSize = true });
            Controls.Add(new Label { Text = "Обложка:", Left = 12, Top = 332, AutoSize = true });
            Controls.AddRange(new Control[] { txtTitle, txtAuthor, txtGenre, txtPrice, txtStock, txtDesc, txtTags, txtCover, btnCover, btnSave, btnCancel });

            LoadBook();
            btnCover.Click += (s, e) => ChooseCover();
            btnSave.Click += (s, e) => Save();
            btnCancel.Click += (s, e) => Close();

            Theme.Apply(this);
        }

        void LoadBook()
        {
            DataRow row = Db.GetBook(bookId);
            if (row == null) { Close(); return; }

            txtTitle.Text = row["Название"]?.ToString() ?? "";
            txtAuthor.Text = row["Автор"]?.ToString() ?? "";
            txtGenre.Text = row["Жанр"]?.ToString() ?? "";
            txtPrice.Text = row["Цена"] != DBNull.Value ? Convert.ToDouble(row["Цена"]).ToString("F2") : "0.00";
            txtStock.Text = row["В наличии"] != DBNull.Value ? Convert.ToInt32(row["В наличии"]).ToString() : "0";
            txtDesc.Text = row["Описание"]?.ToString() ?? "";
            txtTags.Text = row["Теги"]?.ToString() ?? "";
        }

        void ChooseCover()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Выберите обложку",
                Filter = "Изображения (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            try
            {
                // Копируем в папку приложения, чтобы файл не пропал при переносе оригинала
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "covers");
                Directory.CreateDirectory(dir);
                string dest = Path.Combine(dir, $"book_{bookId}{Path.GetExtension(dlg.FileName)}");
                File.Copy(dlg.FileName, dest, overwrite: true);

                coverPath = dest;
                txtCover.Text = dest;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось скопировать изображение: " + ex.Message);
            }
        }

        private void InitializeComponent()
        {

        }

        void Save()
        {
            if (txtTitle.Text.Trim().Length == 0 || txtAuthor.Text.Trim().Length == 0)
            { MessageBox.Show("Заполните название и автора."); return; }

            if (!double.TryParse(txtPrice.Text.Replace(',', '.'), NumberStyles.Any,
                    CultureInfo.InvariantCulture, out double price))
            { MessageBox.Show("Некорректная цена."); return; }

            int stock = int.TryParse(txtStock.Text, out int st) ? st : 0;

            // coverPath == null — обложка не менялась, прежняя сохранится
            Db.UpdateBook(bookId, txtTitle.Text.Trim(), txtAuthor.Text.Trim(), txtGenre.Text.Trim(),
                          price, stock, txtTags.Text.Trim(), txtDesc.Text.Trim(), coverPath);

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
