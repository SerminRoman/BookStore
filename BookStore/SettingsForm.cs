using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BookStore
{
    public class SettingsForm : Form
    {
        readonly ComboBox cmbTheme = new();
        readonly ComboBox cmbScale = new();
        readonly ComboBox cmbCatalogView = new();

        // Кнопка-образец цвета
        readonly Button btnPickColor = new() { FlatStyle = FlatStyle.Flat };

        readonly Button btnSave = new() { Text = "Сохранить настройки" };
        readonly Button btnFullscreen = new() { Text = "Полноэкранный режим" };

        readonly Label lblTheme = new() { Text = "Тема:", AutoSize = true };
        readonly Label lblColor = new() { Text = "Цвет темы:", AutoSize = true };
        readonly Label lblScale = new() { Text = "Масштаб:", AutoSize = true };
        readonly Label lblView = new() { Text = "Вид каталога:", AutoSize = true };

        readonly AppSettings settings;
        Color pickedColor = Color.FromArgb(32, 32, 38);

        public SettingsForm()
        {
            Text = "Настройки";
            ClientSize = new Size(420, 295);          // чуть выше, чтобы влезла новая кнопка
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            cmbTheme.Items.AddRange(new object[] { "Светлая", "Тёмная", "Цветная", "Своя" });
            cmbScale.Items.AddRange(new object[] { "75%", "100%", "125%", "150%" });
            cmbCatalogView.Items.AddRange(new object[] { "Список", "2 колонки", "3 колонки" });

            Controls.Add(lblTheme);
            Controls.Add(cmbTheme);
            Controls.Add(lblColor);
            Controls.Add(btnPickColor);
            Controls.Add(lblScale);
            Controls.Add(cmbScale);
            Controls.Add(lblView);
            Controls.Add(cmbCatalogView);
            Controls.Add(btnSave);
            Controls.Add(btnFullscreen);

            settings = AppSettings.Load();
            LoadSettingsToControls();

            cmbTheme.SelectedIndexChanged += (s, e) =>
            {
                btnPickColor.Enabled = cmbTheme.SelectedIndex == 3;
            };
            btnPickColor.Click += (s, e) => PickColor();
            btnSave.Click += (s, e) => SaveSettings();
            btnFullscreen.Click += (s, e) => ToggleFullscreen();

            Theme.Apply(this);
            Relayout();
            UpdateColorButton();
        }

        public void Relayout()
        {
            float s = (float)Theme.Scale;

            ClientSize = new Size((int)(420 * s), (int)(295 * s));

            lblTheme.SetBounds((int)(25 * s), (int)(18 * s), 0, 0);
            lblColor.SetBounds((int)(25 * s), (int)(57 * s), 0, 0);
            lblScale.SetBounds((int)(25 * s), (int)(113 * s), 0, 0);
            lblView.SetBounds((int)(25 * s), (int)(158 * s), 0, 0);

            foreach (var lbl in new[] { lblTheme, lblColor, lblScale, lblView })
                lbl.Font = new Font(lbl.Font.FontFamily, 9f * s, FontStyle.Regular);

            cmbTheme.SetBounds((int)(140 * s), (int)(15 * s), (int)(200 * s), 0);
            btnPickColor.SetBounds((int)(140 * s), (int)(52 * s), (int)(200 * s), (int)(30 * s));
            cmbScale.SetBounds((int)(140 * s), (int)(110 * s), (int)(200 * s), 0);
            cmbCatalogView.SetBounds((int)(140 * s), (int)(155 * s), (int)(200 * s), 0);
            btnSave.SetBounds((int)(140 * s), (int)(200 * s), (int)(200 * s), (int)(30 * s));
            btnFullscreen.SetBounds((int)(140 * s), (int)(240 * s), (int)(200 * s), (int)(30 * s));
        }

        void LoadSettingsToControls()
        {
            switch (settings.ThemeName)
            {
                case "light": cmbTheme.SelectedIndex = 0; break;
                case "dark": cmbTheme.SelectedIndex = 1; break;
                case "colorful": cmbTheme.SelectedIndex = 2; break;
                default: cmbTheme.SelectedIndex = 3; break;
            }

            if (settings.Scale == 1.25) cmbScale.SelectedIndex = 2;
            else if (settings.Scale == 1.5) cmbScale.SelectedIndex = 3;
            else if (settings.Scale == 0.75) cmbScale.SelectedIndex = 0;
            else cmbScale.SelectedIndex = 1;

            switch (settings.CatalogView)
            {
                case "grid2": cmbCatalogView.SelectedIndex = 1; break;
                case "grid3": cmbCatalogView.SelectedIndex = 2; break;
                default: cmbCatalogView.SelectedIndex = 0; break;
            }

            if (Theme.TryParseHex(settings.CustomColorHex, out Color c))
                pickedColor = c;

            UpdateColorButton();
        }

        void UpdateColorButton()
        {
            btnPickColor.BackColor = pickedColor;
            bool darkBackground = pickedColor.R * 0.3 + pickedColor.G * 0.6 + pickedColor.B * 0.1 < 128;
            btnPickColor.ForeColor = darkBackground ? Color.White : Color.Black;
            btnPickColor.Text = $"#{pickedColor.R:X2}{pickedColor.G:X2}{pickedColor.B:X2}   —   выбрать цвет";
        }

        void PickColor()
        {
            using var dlg = new ColorDialog { FullOpen = true, Color = pickedColor };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            pickedColor = dlg.Color;
            UpdateColorButton();
        }

        void SaveSettings()
        {
            int themeIdx = cmbTheme.SelectedIndex;
            settings.ThemeName = themeIdx == 0 ? "light"
                               : themeIdx == 1 ? "dark"
                               : themeIdx == 2 ? "colorful"
                               : "custom";

            settings.CustomColorHex = $"#{pickedColor.R:X2}{pickedColor.G:X2}{pickedColor.B:X2}";

            int scaleIdx = cmbScale.SelectedIndex;
            settings.Scale = scaleIdx == 0 ? 0.75
                           : scaleIdx == 2 ? 1.25
                           : scaleIdx == 3 ? 1.5
                           : 1.0;

            int viewIdx = cmbCatalogView.SelectedIndex;
            settings.CatalogView = viewIdx == 0 ? "list" : (viewIdx == 1 ? "grid2" : "grid3");

            settings.Save();
            ApplySettingsGlobally();
            MessageBox.Show("Настройки сохранены и применены.");
        }

        void ToggleFullscreen()
        {
            // Ищем открытую форму каталога (если она есть)
            var catalog = Application.OpenForms.OfType<CatalogForm>().FirstOrDefault();
            if (catalog == null) return;

            catalog.WindowState = catalog.WindowState == FormWindowState.Maximized
                ? FormWindowState.Normal
                : FormWindowState.Maximized;

            // Убираем/возвращаем границу и заголовок, чтобы было «по-настоящему» полноэкранно
            catalog.FormBorderStyle = catalog.WindowState == FormWindowState.Maximized
                ? FormBorderStyle.None
                : FormBorderStyle.Sizable;

            // Если ушли из полноэкранного — возвращаем нормальный размер
            if (catalog.WindowState == FormWindowState.Normal)
            {
                catalog.ClientSize = new Size(780, 478);
            }

            // Пересчитываем раскладку под текущий масштаб и новый размер окна
            catalog.Relayout();
        }

        private void InitializeComponent()
        {

        }

        void ApplySettingsGlobally()
        {
            Theme.Scale = settings.Scale;
            Theme.SetTheme(settings.ThemeName, settings.CustomColorHex);

            foreach (Form f in Application.OpenForms)
            {
                Theme.Apply(f);
                if (f is CatalogForm cf)
                    cf.ApplyView();
            }

            Relayout();
            UpdateColorButton();
        }
    }
}
