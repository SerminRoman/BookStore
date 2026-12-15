using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BookStore
{
    public class CatalogForm : Form
    {
        readonly DataGridView dgv = new()
        {
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
        };
        readonly Panel cardsPanel = new() { AutoScroll = true, Visible = false };
        readonly TextBox txtDesc = new()
        {
            ReadOnly = true,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical
        };

        // Фильтры
        readonly ComboBox cmbGenre = new();
        readonly TextBox txtTags = new()
        {
            PlaceholderText = "Теги (через запятую)"
        };

        readonly TextBox txtSearch = new()
        {
            PlaceholderText = "Поиск: название, автор, жанр, теги",
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        readonly Button btnMore = new()
        {
            Text = "⋮",
            Width = 30,
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        readonly Button btnPreorder = new() { Text = "Предзаказать" };
        readonly Button btnAdmin = new() { Text = "Админ-панель" };
        readonly Button btnMy = new() { Text = "Мои предзаказы" };

        readonly AppSettings settings = AppSettings.Load();
        string currentView;

        public CatalogForm()
        {
            Text = $"Книжный магазин — {CurrentUser.Login}";
            ClientSize = new Size(780, 522);
            StartPosition = FormStartPosition.CenterScreen;

            currentView = settings.CatalogView;

            Controls.Add(dgv);
            Controls.Add(cardsPanel);
            Controls.Add(txtDesc);
            Controls.Add(cmbGenre);
            Controls.Add(txtTags);
            Controls.Add(txtSearch);
            Controls.Add(btnMore);
            Controls.Add(btnPreorder);
            Controls.Add(btnAdmin);
            Controls.Add(btnMy);

            btnAdmin.Visible = CurrentUser.IsAdmin;

            FillGenres();

            // Меню «Дополнительно»
            var moreMenu = new ContextMenuStrip();
            moreMenu.Items.Add("Профиль", null, (s, e) => new ProfileForm().ShowDialog());
            moreMenu.Items.Add("Настройки", null, (s, e) =>
            {
                new SettingsForm().ShowDialog();
                ApplyView();
            });
            moreMenu.Items.Add("Поддержка", null, (s, e) => new SupportForm().ShowDialog());
            moreMenu.Items.Add("О приложении", null, (s, e) => new AboutForm().ShowDialog());
            moreMenu.RenderMode = ToolStripRenderMode.Professional;
            Theme.ApplyMenu(moreMenu);
            btnMore.Click += (s, e) => moreMenu.Show(btnMore, new Point(0, btnMore.Height));

            // Мгновенная фильтрация
            txtSearch.TextChanged += (s, e) => Reload();
            txtTags.TextChanged += (s, e) => Reload();
            cmbGenre.SelectedIndexChanged += (s, e) => Reload();

            // Краткое описание выбранной книги
            dgv.SelectionChanged += (s, e) =>
            {
                try
                {
                    if (dgv.CurrentRow != null && dgv.Columns.Contains("Id"))
                        txtDesc.Text = Db.GetDescription(Convert.ToInt32(dgv.CurrentRow.Cells["Id"].Value));
                }
                catch { /* загрузка данных ещё не завершена */ }
            };

            // Предзаказ выбранной книги
            btnPreorder.Click += (s, e) =>
            {
                if (currentView == "list" && dgv.CurrentRow == null)
                { MessageBox.Show("Выберите книгу в каталоге."); return; }

                int id = currentView == "list"
                    ? Convert.ToInt32(dgv.CurrentRow.Cells["Id"].Value)
                    : GetSelectedCardBookId();

                if (id < 0) { MessageBox.Show("Выберите книгу в каталоге."); return; }

                Db.MakePreorder(id);
                MessageBox.Show("Предзаказ оформлен!");
            };

            btnAdmin.Click += (s, e) => { new AdminForm().ShowDialog(); Reload(); };
            btnMy.Click += (s, e) => new PreordersForm().ShowDialog();

            Resize += (s, e) =>
            {
                Relayout();
                if (cardsPanel.Visible) BuildCards();
            };

            Load += (s, e) => { Reload(); Relayout(); };
            Theme.Apply(this);
            Relayout();
        }

        void FillGenres()
        {
            cmbGenre.Items.Clear();
            cmbGenre.Items.Add("Все жанры");
            try
            {
                foreach (DataRow row in Db.GetGenres().Rows)
                    cmbGenre.Items.Add(row["Жанр"].ToString());
            }
            catch { /* жанров нет — остаётся «Все жанры» */ }
            cmbGenre.SelectedIndex = 0;
        }

        // Пересчёт раскладки под масштаб и текущий размер окна
        public void Relayout()
        {
            float s = (float)Theme.Scale;

            if (WindowState != FormWindowState.Maximized)
                ClientSize = new Size((int)(780 * s), (int)(522 * s));

            int top = (int)(8 * s);
            int btnH = (int)(30 * s);
            int gap = (int)(10 * s);

            // Строка 1: кнопки
            btnPreorder.SetBounds(10, top, (int)(120 * s), btnH);
            btnAdmin.SetBounds(btnPreorder.Right + gap, top, (int)(130 * s), btnH);
            btnMy.SetBounds(btnAdmin.Right + gap, top, (int)(150 * s), btnH);

            btnMore.SetBounds(ClientSize.Width - 10 - (int)(34 * s), top, (int)(34 * s), btnH);
            btnMore.Font = new Font("Segoe UI", 12f * s, FontStyle.Bold);

            // Строка 2: фильтры — жанр и теги
            int filterTop = top + btnH + (int)(4 * s);
            cmbGenre.Font = new Font(cmbGenre.Font.FontFamily, 9f * s);
            cmbGenre.SetBounds(10, filterTop, (int)(140 * s), 0);

            txtTags.Font = new Font(txtTags.Font.FontFamily, 9f * s);
            txtTags.SetBounds(cmbGenre.Right + gap, filterTop,
                ClientSize.Width - 10 - cmbGenre.Right - gap, txtTags.PreferredHeight);

            // Строка 3: поиск
            int searchTop = txtTags.Bottom + (int)(4 * s);
            txtSearch.Font = new Font(txtSearch.Font.FontFamily, 9f * s);
            txtSearch.SetBounds(10, searchTop, ClientSize.Width - 20, txtSearch.PreferredHeight);

            // Контент
            dgv.RowTemplate.MinimumHeight = (int)(26 * s);
            int contentTop = txtSearch.Bottom + (int)(8 * s);
            int descHeight = (int)(95 * s);
            int contentHeight = ClientSize.Height - contentTop - descHeight - (int)(8 * s);

            dgv.SetBounds(10, contentTop, ClientSize.Width - 20, Math.Max(contentHeight, (int)(100 * s)));
            cardsPanel.SetBounds(dgv.Left, dgv.Top, dgv.Width, dgv.Height);
            txtDesc.SetBounds(10, contentTop + contentHeight + (int)(5 * s),
                              ClientSize.Width - 20, descHeight);
        }

        public void ApplyView()
        {
            currentView = AppSettings.Load().CatalogView;
            Reload();
            Relayout();
        }

        int GetSelectedCardBookId()
        {
            foreach (Control c in cardsPanel.Controls)
                if (c is Panel card && card.Tag is int id && card.BackColor.Name != "Transparent")
                    return id;
            return -1;
        }

        public void Reload() => ApplyFilters();

        void ApplyFilters()
        {
            string search = txtSearch.Text;
            string genre = cmbGenre.SelectedItem?.ToString();
            if (genre == "Все жанры") genre = null;
            string tags = txtTags.Text;

            var table = Db.SearchBooks(search, genre, tags);

            if (currentView == "list")
            {
                dgv.Visible = true;
                cardsPanel.Visible = false;
                dgv.DataSource = table;

                // Колонка с картинкой обложки. Путь может лежать в самой таблице
                // (у админа) либо подтягиваться по Id — колонка нужна в обоих случаях
                if (!dgv.Columns.Contains("Cover"))
                {
                    var col = new DataGridViewImageColumn
                    {
                        Name = "Cover",
                        HeaderText = "Обложка",
                        Width = (int)(60 * Theme.Scale),
                        AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                        ImageLayout = DataGridViewImageCellLayout.Zoom
                    };
                    dgv.Columns.Insert(0, col);
                }

                // Колонка «Наличие» с цветовой индикацией
                if (!dgv.Columns.Contains("StockStatus"))
                {
                    var col = new DataGridViewTextBoxColumn
                    {
                        Name = "StockStatus",
                        HeaderText = "Наличие",
                        Width = (int)(100 * Theme.Scale),
                        AutoSizeMode = DataGridViewAutoSizeColumnMode.None
                    };
                    dgv.Columns.Add(col);
                }

                ColorizeStockStatus();
                FillCoverImagesAsync();

                if (dgv.Columns.Contains("Id")) dgv.Columns["Id"].Visible = false;
                // Колонку CoverPath показываем только администраторам
                if (dgv.Columns.Contains("CoverPath") && !CurrentUser.IsAdmin)
                    dgv.Columns["CoverPath"].Visible = false;
                return;
            }

            dgv.Visible = false;
            cardsPanel.Visible = true;
            BuildCards();
        }

        // Индикация наличия: зелёный — в наличии, жёлтый — мало, красный — нет
        void ColorizeStockStatus()
        {
            if (!dgv.Columns.Contains("StockStatus") || !dgv.Columns.Contains("В наличии")) return;

            foreach (DataGridViewRow row in dgv.Rows)
            {
                if (row.IsNewRow) continue;

                int stock = 0;
                int.TryParse(row.Cells["В наличии"].Value?.ToString(), out stock);

                var info = StockInfo(stock);
                var cell = row.Cells["StockStatus"];

                cell.Value = info.Text;
                cell.Style.BackColor = info.Back;
                cell.Style.ForeColor = info.Fore;
                cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
        }

        // Палитра наличия с учётом темы
        static (string Text, Color Back, Color Fore) StockInfo(int stock)
        {
            if (stock > 5)
                return Theme.Dark
                    ? ("в наличии", Color.FromArgb(28, 80, 45), Color.LightGreen)
                    : ("в наличии", Color.FromArgb(200, 235, 200), Color.FromArgb(0, 100, 40));

            if (stock > 0)
                return Theme.Dark
                    ? ("мало", Color.FromArgb(95, 80, 30), Color.Gold)
                    : ("мало", Color.FromArgb(255, 240, 200), Color.FromArgb(130, 95, 0));

            return Theme.Dark
                ? ("нет в наличии", Color.FromArgb(95, 35, 35), Color.LightCoral)
                : ("нет в наличии", Color.FromArgb(240, 200, 200), Color.FromArgb(140, 20, 20));
        }

        // Безопасное получение пути к обложке из строки таблицы
        // (колонка CoverPath есть только у администратора)
        string GetCoverPath(DataRow row)
        {
            if (row == null) return null;
            if (!row.Table.Columns.Contains("CoverPath")) return null;
            object v = row["CoverPath"];
            return (v == null || v == DBNull.Value || string.IsNullOrWhiteSpace(v.ToString()))
                ? null : v.ToString();
        }

        // Путь к обложке: сначала из строки (если колонка есть),
        // иначе отдельным запросом по Id — так работает и для обычного пользователя
        string GetCoverPathFor(DataRow row)
            => GetCoverPath(row) ?? Db.GetCoverPath(Convert.ToInt32(row["Id"]));

        Image LoadCoverImage(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            try
            {
                if (path.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    return LoadImageFromUrl(path);

                if (File.Exists(path))
                {
                    using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
                    return Image.FromStream(fs);
                }
            }
            catch { /* тихо игнорируем ошибки загрузки */ }
            return null;
        }

        async Task FillCoverImagesAsync()
        {
            // Колонка CoverPath в таблице может отсутствовать (не-админ) —
            // для таких строк путь подтянем по Id, поэтому проверяем только «Cover»
            if (!dgv.Columns.Contains("Cover")) return;

            bool hasCoverColumn = dgv.Columns.Contains("CoverPath");

            var jobs = new List<(DataGridViewRow Row, string Path)>();
            foreach (var r in dgv.Rows.Cast<DataGridViewRow>()
                         .Where(r => !r.IsNewRow && r.Cells["Cover"] is DataGridViewImageCell))
            {
                string path = null;
                if (hasCoverColumn)
                {
                    object v = r.Cells["CoverPath"].Value;
                    if (v != null && v != DBNull.Value && !string.IsNullOrWhiteSpace(v.ToString()))
                        path = v.ToString();
                }

                if (path == null)
                {
                    int id = Convert.ToInt32(r.Cells["Id"].Value);
                    path = Db.GetCoverPath(id);
                }

                jobs.Add((r, path));
            }

            int size = (int)(50 * Theme.Scale);
            Image placeholder = CreatePlaceholderImage(size);

            await Task.Run(() =>
            {
                foreach (var job in jobs)
                {
                    if (!dgv.IsHandleCreated || dgv.IsDisposed) return;

                    var cell = job.Row.Cells["Cover"] as DataGridViewImageCell;
                    var img = LoadCoverImage(job.Path) ?? placeholder;

                    dgv.BeginInvoke(new Action(() =>
                    {
                        if (cell != null && cell.DataGridView != null && !cell.DataGridView.IsDisposed)
                            cell.Value = img;
                    }));
                }
            });
        }

        Image CreatePlaceholderImage(int size)
        {
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(230, 230, 235));
                using var pen = new Pen(Color.LightGray, 2);
                var rect = new Rectangle(3, 3, size - 6, size - 6);
                g.DrawRectangle(pen, rect);
                using var brush = new SolidBrush(Color.FromArgb(180, 180, 190));
                int w = size / 4, h = size / 2;
                g.FillRectangle(brush, (size - w) / 2, (size - h) / 2, w, h);
            }
            return bmp;
        }

        Image LoadImageFromUrl(string url)
        {
            using var client = new System.Net.WebClient();
            var data = client.DownloadData(url);
            using var ms = new MemoryStream(data);
            return Image.FromStream(ms);
        }

        private void InitializeComponent()
        {

        }

        // Карточки: обложка, текст, цветная индикация наличия
        void BuildCards()
        {
            cardsPanel.Controls.Clear();

            float s = (float)Theme.Scale;
            int columns = currentView == "grid2" ? 2 : 3;
            int margin = (int)(10 * s);
            int cardHeight = (int)(250 * s);

            int available = cardsPanel.ClientSize.Width
                          - margin * (columns + 1)
                          - SystemInformation.VerticalScrollBarWidth;
            int cardWidth = Math.Max((int)(200 * s), available / columns);

            int coverHeight = (int)(110 * s);

            var table = Db.SearchBooks(txtSearch.Text,
                cmbGenre.SelectedItem?.ToString() == "Все жанры"
                    ? null : cmbGenre.SelectedItem?.ToString(),
                txtTags.Text);
            int index = 0;

            foreach (DataRow row in table.Rows)
            {
                int col = index % columns;
                int r = index / columns;

                var card = new Panel
                {
                    Left = margin + col * (cardWidth + margin),
                    Top = margin + r * (cardHeight + margin),
                    Width = cardWidth,
                    Height = cardHeight,
                    BorderStyle = BorderStyle.FixedSingle,
                    Cursor = Cursors.Hand,
                    Tag = Convert.ToInt32(row["Id"])
                };

                var coverBox = new PictureBox
                {
                    Left = 5,
                    Top = 5,
                    Width = cardWidth - 10,
                    Height = coverHeight,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    BorderStyle = BorderStyle.None
                };
                // Путь берём из строки, а если колонки нет — запросом по Id
                coverBox.Image = LoadCoverImage(GetCoverPathFor(row))
                              ?? CreatePlaceholderImage(coverBox.Height);
                card.Controls.Add(coverBox);

                int stock = 0;
                int.TryParse(row["В наличии"]?.ToString(), out stock);
                var stockInfo = StockInfo(stock);

                var lblTitle = new Label
                {
                    Text = row["Название"].ToString(),
                    Font = new Font("Segoe UI", 11f * s, FontStyle.Bold),
                    Location = new Point(10, coverBox.Bottom + 4),
                    AutoSize = false,
                    Width = cardWidth - 20,
                    Height = (int)(24 * s)
                };
                var lblAuthor = new Label
                {
                    Text = $"{row["Автор"]} • {row["Жанр"]}",
                    Location = new Point(10, lblTitle.Bottom + 2),
                    AutoSize = false,
                    Width = cardWidth - 20,
                    Height = (int)(20 * s)
                };
                var lblPrice = new Label
                {
                    Text = $"{Convert.ToDouble(row["Цена"]):0} ₽  •  в наличии: {row["В наличии"]}",
                    Location = new Point(10, lblAuthor.Bottom + 2),
                    AutoSize = false,
                    Width = cardWidth - 20,
                    Height = (int)(20 * s)
                };

                // Цветная метка наличия — маленькая плашка с текстом
                var lblStock = new Label
                {
                    Text = stockInfo.Text,
                    BackColor = stockInfo.Back,
                    ForeColor = stockInfo.Fore,
                    Location = new Point(10, lblPrice.Bottom + 3),
                    AutoSize = false,
                    Width = (int)(110 * s),
                    Height = (int)(18 * s),
                    TextAlign = ContentAlignment.MiddleCenter
                };

                var lblTags = new Label
                {
                    Text = "Теги: " + row["Теги"],
                    ForeColor = Color.Gray,
                    Location = new Point(10, lblStock.Bottom + 3),
                    AutoSize = false,
                    Width = cardWidth - 20,
                    Height = (int)(30 * s)
                };

                card.Controls.AddRange(new Control[]
                    { lblTitle, lblAuthor, lblPrice, lblStock, lblTags });

                // Выбор карточки и показ краткого описания
                card.Click += (sender, e) =>
                {
                    foreach (Control c in cardsPanel.Controls)
                        if (c is Panel p) p.BackColor = Theme.Dark
                            ? Color.FromArgb(32, 32, 38) : Color.White;

                    card.BackColor = Color.FromArgb(64, 96, 160);
                    txtDesc.Text = Db.GetDescription(Convert.ToInt32(card.Tag));
                };

                cardsPanel.Controls.Add(card);
                index++;
            }

            Theme.Apply(cardsPanel);
        }
    }
}
