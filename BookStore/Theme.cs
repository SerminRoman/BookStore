using System;
using System.Drawing;
using System.Windows.Forms;

namespace BookStore
{
    public static class Theme
    {
        public static bool Dark = true;
        public static double Scale = 1.0;                 // масштаб шрифтов (из настроек)

        // Цвет фона «своей» темы; если не задан — используется обычная тёмная палитра
        static Color customBack = Color.Empty;

        // Выбор темы по имени из настроек
        public static void SetTheme(string name, string customColorHex)
        {
            switch (name)
            {
                case "light":
                    Dark = false;
                    customBack = Color.Empty;
                    break;

                case "colorful":
                    Dark = false;
                    // «Цветная» тема: тёплый фон и мягкие акценты
                    customBack = Color.FromArgb(250, 240, 225);
                    break;

                case "custom":
                    Dark = true;
                    // Безопасный разбор: без исключений, принимает 6 или 8 hex-знаков
                    if (TryParseHex(customColorHex, out Color c))
                        customBack = c;
                    else
                        customBack = Color.FromArgb(32, 32, 38);   // цвет по умолчанию
                    break;

                default: // "dark"
                    Dark = true;
                    customBack = Color.Empty;
                    break;
            }
        }

        // Безопасный разбор HEX-цвета: возвращает false вместо исключения
        public static bool TryParseHex(string hex, out Color color)
        {
            color = Color.Empty;
            if (string.IsNullOrWhiteSpace(hex)) return false;

            string s = hex.Trim().TrimStart('#');

            // 8 знаков — формат с альфа-каналом (#AARRGGBB): отбрасываем первые два
            if (s.Length == 8) s = s.Substring(2);

            if (s.Length != 6) return false;

            foreach (char ch in s)
                if (!Uri.IsHexDigit(ch)) return false;

            color = ColorTranslator.FromHtml("#" + s);
            return true;
        }

        public static void Apply(Control root)
        {
            Color back = customBack != Color.Empty ? customBack
                         : Dark ? Color.FromArgb(32, 32, 38) : Color.White;
            Color fore = Dark ? Color.Gainsboro : Color.FromArgb(30, 30, 40);
            Color accent = Dark ? Color.FromArgb(64, 96, 160) : Color.FromArgb(225, 238, 255);
            Color field = Dark ? Color.FromArgb(48, 48, 56) : Color.White;
            Color header = Dark ? Color.FromArgb(64, 64, 72) : Color.FromArgb(235, 238, 245);

            if (root is Form f) f.BackColor = back;

            foreach (Control c in root.Controls)
            {
                if (c is Button b)
                {
                    b.FlatStyle = FlatStyle.Flat;
                    b.BackColor = accent;
                    b.ForeColor = fore;
                    b.Font = new Font(b.Font.FontFamily, 10f * (float)Scale, b.Font.Style);

                    // Масштабируем размер кнопки: базовый размер запоминаем при первом
                    // применении темы, чтобы повторные применения не «раздували» кнопку.
                    // Минимум высоты — 30 px, чтобы текст не обрезался при 100%.
                    if (b.Tag is not Size baseSize)
                    {
                        baseSize = new Size(b.Width, Math.Max(b.Height, 30));
                        b.Tag = baseSize;
                    }
                    b.Size = new Size(
                        (int)Math.Round(baseSize.Width * Scale),
                        (int)Math.Round(Math.Max(baseSize.Height, 30) * Scale));
                }
                else if (c is TextBox box)
                {
                    box.BackColor = field;
                    box.ForeColor = fore;
                    box.BorderStyle = BorderStyle.FixedSingle;
                    box.Font = new Font(box.Font.FontFamily, 9f * (float)Scale, box.Font.Style);

                    // Однострочное поле подстраивает высоту под новый шрифт
                    if (!box.Multiline) box.Height = box.PreferredHeight;
                }
                else if (c is ComboBox combo)
                {
                    combo.BackColor = field;
                    combo.ForeColor = fore;
                    combo.FlatStyle = FlatStyle.Flat;
                    combo.Font = new Font(combo.Font.FontFamily, 9f * (float)Scale, combo.Font.Style);
                    // Высота ComboBox подстраивается под шрифт автоматически
                }
                else if (c is NumericUpDown numeric)
                {
                    numeric.BackColor = field;
                    numeric.ForeColor = fore;
                    numeric.BorderStyle = BorderStyle.FixedSingle;
                }
                else if (c is DataGridView g)
                {
                    g.BackgroundColor = back;
                    g.EnableHeadersVisualStyles = false;
                    g.DefaultCellStyle.BackColor = field;
                    g.DefaultCellStyle.ForeColor = fore;
                    g.DefaultCellStyle.SelectionBackColor = accent;
                    g.ColumnHeadersDefaultCellStyle.BackColor = header;
                    g.ColumnHeadersDefaultCellStyle.ForeColor = fore;
                    g.GridColor = Dark ? Color.FromArgb(70, 70, 78) : Color.LightGray;

                    g.ColumnHeadersDefaultCellStyle.Font =
                        new Font(g.Font.FontFamily, 9f * (float)Scale, g.Font.Style);
                    g.DefaultCellStyle.Font =
                        new Font(g.Font.FontFamily, 8.5f * (float)Scale, g.Font.Style);
                }
                else if (c is MenuStrip ms)
                {
                    ms.BackColor = header;
                    ms.ForeColor = fore;
                    continue;
                }
                else
                {
                    c.BackColor = back;
                    c.ForeColor = fore;
                }

                Apply(c); // рекурсивно для вложенных контролов
            }
        }

        // Окраска всплывающих меню (ContextMenuStrip не входит в Controls формы)
        public static void ApplyMenu(ContextMenuStrip menu)
        {
            Color back = Dark ? Color.FromArgb(40, 40, 48) : Color.White;
            Color fore = Dark ? Color.Gainsboro : Color.FromArgb(30, 30, 40);

            menu.BackColor = back;
            menu.ForeColor = fore;
            menu.Renderer = new ToolStripProfessionalRenderer(new ThemeColors());
            foreach (ToolStripItem item in menu.Items)
            {
                item.BackColor = back;
                item.ForeColor = fore;
            }
        }
    }

    // Цвета для отрисовки меню (подсветка пункта при наведении и т.п.)
    public class ThemeColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected =>
            Theme.Dark ? Color.FromArgb(64, 96, 160) : Color.FromArgb(225, 238, 255);
        public override Color MenuItemBorder =>
            Theme.Dark ? Color.FromArgb(64, 96, 160) : Color.FromArgb(160, 190, 230);
        public override Color ToolStripDropDownBackground =>
            Theme.Dark ? Color.FromArgb(40, 40, 48) : Color.White;
        public override Color ImageMarginGradientBegin =>
            Theme.Dark ? Color.FromArgb(40, 40, 48) : Color.White;
        public override Color ImageMarginGradientMiddle =>
            Theme.Dark ? Color.FromArgb(40, 40, 48) : Color.White;
        public override Color ImageMarginGradientEnd =>
            Theme.Dark ? Color.FromArgb(40, 40, 48) : Color.White;
    }
}
