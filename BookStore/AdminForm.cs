using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace BookStore
{
    public class AdminForm : Form
    {
        readonly DataGridView dgv = new()
        {
            Left = 10,
            Top = 10,
            Width = 500,
            Height = 430,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        readonly TextBox txtTitle = new() { Left = 530, Top = 65, Width = 350 };
        readonly TextBox txtAuthor = new() { Left = 530, Top = 120, Width = 350 };
        readonly TextBox txtGenre = new() { Left = 530, Top = 175, Width = 350 };
        readonly TextBox txtPrice = new() { Left = 530, Top = 230, Width = 150 };
        readonly TextBox txtStock = new() { Left = 690, Top = 230, Width = 100 };
        readonly TextBox txtDesc = new() { Left = 530, Top = 285, Width = 350, Height = 60, Multiline = true, ScrollBars = ScrollBars.Vertical };
        readonly TextBox txtTags = new() { Left = 530, Top = 375, Width = 350 };
        readonly Button btnAdd = new() { Text = "Добавить", Left = 530, Top = 410, Width = 160 };
        readonly Button btnDelete = new() { Text = "Удалить выбранную", Left = 710, Top = 410, Width = 170 };

        readonly Button btnEdit = new() { Text = "Редактировать выбранную", Left = 10, Top = 445, Width = 190 };
        readonly Button btnExport = new() { Text = "Экспорт в CSV", Left = 210, Top = 445, Width = 130 };
        readonly Button btnImport = new() { Text = "Импорт из CSV", Left = 350, Top = 445, Width = 130 };
        readonly Button btnUsers = new() { Text = "Пользователи", Left = 490, Top = 445, Width = 130 };

        public AdminForm()
        {
            Text = "Админ-панель — каталог книг";
            ClientSize = new Size(900, 490);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            Controls.Add(dgv);
            Controls.Add(new Label { Text = "Название:", Left = 530, Top = 45, AutoSize = true });
            Controls.Add(new Label { Text = "Автор:", Left = 530, Top = 100, AutoSize = true });
            Controls.Add(new Label { Text = "Жанр:", Left = 530, Top = 155, AutoSize = true });
            Controls.Add(new Label { Text = "Цена:", Left = 530, Top = 210, AutoSize = true });
            Controls.Add(new Label { Text = "Кол-во:", Left = 690, Top = 210, AutoSize = true });
            Controls.Add(new Label { Text = "Описание:", Left = 530, Top = 265, AutoSize = true });
            Controls.Add(new Label { Text = "Теги (через запятую):", Left = 530, Top = 355, AutoSize = true });
            Controls.AddRange(new Control[] { txtTitle, txtAuthor, txtGenre, txtPrice, txtStock, txtDesc, txtTags, btnAdd, btnDelete,
                                              btnEdit, btnExport, btnImport, btnUsers });

            btnAdd.Click += (s, e) =>
            {
                if (txtTitle.Text.Trim().Length == 0 || txtAuthor.Text.Trim().Length == 0)
                { MessageBox.Show("Заполните название и автора."); return; }

                if (!double.TryParse(txtPrice.Text.Replace(',', '.'), NumberStyles.Any,
                        CultureInfo.InvariantCulture, out double price))
                { MessageBox.Show("Некорректная цена."); return; }

                int stock = int.TryParse(txtStock.Text, out stock) ? stock : 0;

                Db.AddBook(txtTitle.Text.Trim(), txtAuthor.Text.Trim(), txtGenre.Text.Trim(),
                           price, stock, txtTags.Text.Trim(), txtDesc.Text.Trim());
                Clear();
                Reload();
            };

            btnDelete.Click += (s, e) =>
            {
                if (dgv.CurrentRow == null) { MessageBox.Show("Выберите книгу для удаления."); return; }
                int id = Convert.ToInt32(dgv.CurrentRow.Cells["Id"].Value);
                if (MessageBox.Show("Удалить выбранную книгу?", "Подтверждение",
                        MessageBoxButtons.YesNo) == DialogResult.Yes)
                {
                    Db.DeleteBook(id);
                    Reload();
                }
            };

            // Пункт 4: редактирование выбранной книги
            btnEdit.Click += (s, e) =>
            {
                if (dgv.CurrentRow == null) { MessageBox.Show("Выберите книгу для редактирования."); return; }
                int id = Convert.ToInt32(dgv.CurrentRow.Cells["Id"].Value);

                if (new EditBookForm(id).ShowDialog() == DialogResult.OK)
                    Reload();
            };

            // Пункт 1: выгрузка каталога в CSV
            btnExport.Click += (s, e) =>
            {
                using var dlg = new SaveFileDialog
                {
                    Title = "Выгрузить каталог",
                    Filter = "Файл CSV (*.csv)|*.csv",
                    FileName = "books.csv"
                };
                if (dlg.ShowDialog() != DialogResult.OK) return;

                int count = Db.ExportBooks(dlg.FileName);
                MessageBox.Show($"Выгружено книг: {count}.");
            };

            // Пункт 1: загрузка каталога из CSV
            btnImport.Click += (s, e) =>
            {
                using var dlg = new OpenFileDialog
                {
                    Title = "Загрузить каталог",
                    Filter = "Файл CSV (*.csv)|*.csv"
                };
                if (dlg.ShowDialog() != DialogResult.OK) return;

                try
                {
                    int added = Db.ImportBooks(dlg.FileName);
                    Reload();
                    MessageBox.Show($"Загружено новых книг: {added}.");
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Ошибка импорта: " + ex.Message);
                }
            };

            // Пункт 2: список пользователей
            btnUsers.Click += (s, e) => new UsersForm().ShowDialog();

            Load += (s, e) => Reload();
            Theme.Apply(this);
        }

        void Reload()
        {
            dgv.DataSource = Db.GetBooks();
            if (dgv.Columns.Contains("Id")) dgv.Columns["Id"].Visible = false;
        }

        private void InitializeComponent()
        {

        }

        void Clear()
        {
            txtTitle.Text = txtAuthor.Text = txtGenre.Text = "";
            txtPrice.Text = txtStock.Text = txtDesc.Text = "";
            txtTags.Text = "";
        }
    }
}
