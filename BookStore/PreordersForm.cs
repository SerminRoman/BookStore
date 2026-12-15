using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace BookStore
{
    public class PreordersForm : Form
    {
        readonly DataGridView dgv = new()
        {
            Left = 10,
            Top = 10,
            Width = 640,
            Height = 380,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize
        };
        readonly Label lblHint = new()
        {
            Left = 10,
            AutoSize = true,
            Text = "Правый клик по предзаказу — доступные действия."
        };

        public PreordersForm()
        {
            Text = "Мои предзаказы";
            ClientSize = new Size(660, 445);
            StartPosition = FormStartPosition.CenterParent;

            Controls.Add(dgv);
            Controls.Add(lblHint);

            // Контекстное меню по правому клику на строке
            var menu = new ContextMenuStrip();
            menu.RenderMode = ToolStripRenderMode.Professional;
            Theme.ApplyMenu(menu);

            if (CurrentUser.IsAdmin)
            {
                // Администратору — смена статуса на любой
                menu.Items.Add("Оформлен", null, (s, e) => SetStatus("new"));
                menu.Items.Add("Подтверждён", null, (s, e) => SetStatus("processing"));
                menu.Items.Add("Выполнен", null, (s, e) => SetStatus("done"));
                menu.Items.Add("Отменён", null, (s, e) => SetStatus("cancelled"));
            }
            else
            {
                // Обычному пользователю — только отмена своего предзаказа
                menu.Items.Add("Отменить предзаказ", null, (s, e) => CancelSelected());
            }

            // Перед показом меню прячем пункт отмены для статусов,
            // которые Db.CancelPreorder всё равно не примет
            menu.Opening += (s, e) =>
            {
                if (CurrentUser.IsAdmin) return;

                bool canCancel = dgv.CurrentRow != null &&
                                 CanCancelRow(dgv.CurrentRow);
                menu.Items[0].Enabled = canCancel;
            };
            dgv.ContextMenuStrip = menu;

            Resize += (s, e) => Relayout();
            Theme.Apply(this);
            Relayout();
            Reload();
        }

        public void Relayout()
        {
            float s = (float)Theme.Scale;

            if (WindowState != FormWindowState.Maximized)
                ClientSize = new Size((int)(660 * s), (int)(445 * s));

            dgv.RowTemplate.MinimumHeight = (int)(26 * s);
            dgv.SetBounds(10, 10, ClientSize.Width - 20, ClientSize.Height - 20 - lblHint.Height - (int)(6 * s));
            lblHint.SetBounds(10, dgv.Bottom + (int)(4 * s), 0, 0);
            lblHint.Font = new Font(lblHint.Font.FontFamily, 8.25f * s);
        }

        void Reload()
        {
            dgv.DataSource = Db.GetPreorders();

            if (dgv.Columns.Contains("Id")) dgv.Columns["Id"].Visible = false;

            // Высота строк по масштабу
            dgv.RowTemplate.MinimumHeight = (int)(26 * Theme.Scale);

            ColorizeOrders();
        }

        // Отмену можно выполнить у своего предзаказа в статусе «Оформлен»
        // или «Отменён» — те же правила, что и в Db.CancelPreorder
        static bool CanCancelRow(DataGridViewRow row)
        {
            string status = row.Cells["Статус"].Value?.ToString() ?? "Оформлен";
            return status != "Подтверждён" && status != "Выполнен";
        }

        void CancelSelected()
        {
            if (dgv.CurrentRow == null) return;
            int id = Convert.ToInt32(dgv.CurrentRow.Cells["Id"].Value);

            if (MessageBox.Show("Отменить этот предзаказ?",
                    "Отмена предзаказа", MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;

            if (Db.CancelPreorder(id, CurrentUser.Id))
            {
                Reload();
            }
            else
            {
                MessageBox.Show("Не удалось отменить предзаказ: возможно, он уже подтверждён или выполнен.");
            }
        }

        void SetStatus(string status)
        {
            if (dgv.CurrentRow == null) return;
            int id = Convert.ToInt32(dgv.CurrentRow.Cells["Id"].Value);
            Db.SetPreorderStatus(id, status);
            Reload();
        }

        // Цветовая индикация: серый — оформлен, жёлтый — подтверждён,
        // зелёный — выполнен, красный — отменён
        void ColorizeOrders()
        {
            if (!dgv.Columns.Contains("Статус")) return;

            foreach (DataGridViewRow row in dgv.Rows)
            {
                if (row.IsNewRow) continue;

                string status = row.Cells["Статус"].Value?.ToString() ?? "new";
                var info = StatusInfo(status);

                var cell = row.Cells["Статус"];
                cell.Value = info.Text;
                cell.Style.BackColor = Theme.Dark ? info.BackDark : info.BackLight;
                cell.Style.ForeColor = Theme.Dark ? info.ForeDark : info.ForeLight;
                cell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
        }

        private void InitializeComponent()
        {

        }

        // Палитра статусов: отдельно для светлой и тёмной тем
        static (string Text, Color BackLight, Color ForeLight, Color BackDark, Color ForeDark)
            StatusInfo(string status)
        {
            switch (status)
            {
                case "processing":
                    return ("Подтверждён",
                        Color.FromArgb(255, 240, 200), Color.FromArgb(130, 95, 0),
                        Color.FromArgb(95, 80, 30), Color.Gold);

                case "done":
                    return ("Выполнен",
                        Color.FromArgb(200, 235, 200), Color.FromArgb(0, 100, 40),
                        Color.FromArgb(28, 80, 45), Color.LightGreen);

                case "cancelled":
                    return ("Отменён",
                        Color.FromArgb(240, 200, 200), Color.FromArgb(140, 20, 20),
                        Color.FromArgb(95, 35, 35), Color.LightCoral);

                default: // "new"
                    return ("Оформлен",
                        Color.FromArgb(225, 225, 228), Color.FromArgb(70, 70, 75),
                        Color.FromArgb(60, 60, 66), Color.Silver);
            }
        }
    }
}
