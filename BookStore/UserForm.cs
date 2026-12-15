using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace BookStore
{
    public class UsersForm : Form
    {
        readonly DataGridView dgv = new()
        {
            Left = 10,
            Top = 10,
            Width = 640,
            Height = 400,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        readonly Button btnSortName = new() { Text = "По имени", Left = 10, Top = 418, Width = 110 };
        readonly Button btnSortRights = new() { Text = "По правам", Left = 128, Top = 418, Width = 110 };
        readonly Button btnRefresh = new() { Text = "Обновить", Left = 246, Top = 418, Width = 110 };
        readonly ContextMenuStrip menu = new();

        DataTable table;   // текущий список пользователей (для сортировки)

        public UsersForm()
        {
            Text = "Пользователи";
            ClientSize = new Size(660, 455);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            Controls.AddRange(new Control[] { dgv, btnSortName, btnSortRights, btnRefresh });

            // Сортировка: по имени (логину) и по правам (сначала админы)
            btnSortName.Click += (s, e) => SortTable("Логин", true);
            btnSortRights.Click += (s, e) => SortTable("IsAdmin", false);
            btnRefresh.Click += (s, e) => Reload();

            // Контекстное меню по правому щелчку на строке (пункт 3)
            menu.Items.Add("Выдать права администратора", null, (s, e) => ToggleAdmin(true));
            menu.Items.Add("Снять права администратора", null, (s, e) => ToggleAdmin(false));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Заблокировать навсегда", null, (s, e) => BlockForever());
            menu.Items.Add("Заблокировать на время…", null, (s, e) => BlockTimed());
            menu.Items.Add("Разблокировать", null, (s, e) => Unblock());

            // Перед показом меню прячем неприменимые пункты:
            // для админа — «выдать», для заблокированного — «заблокировать»
            menu.Opening += (s, e) =>
            {
                int? userId = GetSelectedUserId();
                if (userId == null) { e.Cancel = true; return; }

                DataRowView view = dgv.CurrentRow?.DataBoundItem as DataRowView;
                bool isAdmin = view != null && Convert.ToInt32(view.Row["IsAdmin"]) == 1;
                bool isBlocked = view != null && Convert.ToInt32(view.Row["IsBlocked"]) == 1;
                bool isSelf = userId == CurrentUser.Id;

                menu.Items[0].Visible = !isAdmin;
                menu.Items[1].Visible = isAdmin;
                menu.Items[3].Visible = !isBlocked;   // блокировать навсегда
                menu.Items[4].Visible = !isBlocked;   // блокировать на время
                menu.Items[5].Visible = isBlocked;    // разблокировать

                // Себе права и блокировки не меняем
                if (isSelf)
                {
                    menu.Items[0].Visible = menu.Items[1].Visible = false;
                    menu.Items[3].Visible = menu.Items[4].Visible = menu.Items[5].Visible = false;
                }
            };
            dgv.ContextMenuStrip = menu;

            dgv.MouseUp += (s, e) =>
            {
                if (e.Button == MouseButtons.Right)
                {
                    var hit = dgv.HitTest(e.X, e.Y);
                    if (hit.RowIndex >= 0) dgv.CurrentCell = dgv.Rows[hit.RowIndex].Cells[1];
                }
            };

            Load += (s, e) => Reload();
            Theme.Apply(this);
        }

        void Reload()
        {
            table = Db.GetUsers();
            dgv.DataSource = table;
            foreach (string hidden in new[] { "Id", "IsAdmin", "IsBlocked" })
                if (dgv.Columns.Contains(hidden)) dgv.Columns[hidden].Visible = false;
        }

        void SortTable(string column, bool ascending)
        {
            if (table == null) return;
            table.DefaultView.Sort = $"{column} {(ascending ? "ASC" : "DESC")}";
        }

        int? GetSelectedUserId()
        {
            if (dgv.CurrentRow == null) return null;
            return Convert.ToInt32(dgv.CurrentRow.Cells["Id"].Value);
        }

        void ToggleAdmin(bool grant)
        {
            int? id = GetSelectedUserId();
            if (id == null) return;

            if (grant)
            {
                if (MessageBox.Show("Выдать этому пользователю права администратора?",
                        "Подтверждение", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            }
            else
            {
                if (MessageBox.Show("Снять права администратора?",
                        "Подтверждение", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            }

            Db.SetUserAdmin(id.Value, grant);
            Reload();
        }

        void BlockForever()
        {
            int? id = GetSelectedUserId();
            if (id == null) return;

            if (MessageBox.Show("Заблокировать пользователя навсегда?",
                    "Подтверждение", MessageBoxButtons.YesNo) != DialogResult.Yes) return;

            Db.BlockUser(id.Value, "forever");
            Reload();
        }

        void BlockTimed()
        {
            int? id = GetSelectedUserId();
            if (id == null) return;

            string input = Prompt.Show("Блокировка на время",
                "На сколько дней заблокировать пользователя?", "7");
            if (input == null) return; // нажали Отмена

            if (!double.TryParse(input.Replace(',', '.'),
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out double days) || days <= 0)
            {
                MessageBox.Show("Введите положительное число дней.");
                return;
            }

            DateTime until = DateTime.Now.AddDays(days);
            if (MessageBox.Show($"Заблокировать пользователя до {until:dd.MM.yyyy HH:mm}?",
                    "Подтверждение", MessageBoxButtons.YesNo) != DialogResult.Yes) return;

            Db.BlockUser(id.Value, until.ToString("yyyy-MM-dd HH:mm"));
            Reload();
        }

        private void InitializeComponent()
        {

        }

        void Unblock()
        {
            int? id = GetSelectedUserId();
            if (id == null) return;

            Db.UnblockUser(id.Value);
            Reload();
        }
    }

    // Простой диалог ввода значения
    static class Prompt
    {
        public static string Show(string title, string text, string defaultValue = "")
        {
            string result = null;

            using var form = new Form
            {
                Text = title,
                ClientSize = new Size(300, 110),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent
            };

            var lbl = new Label { Text = text, Left = 12, Top = 12, AutoSize = true };
            var tb = new TextBox { Left = 12, Top = 34, Width = 260, Text = defaultValue };
            var ok = new Button { Text = "ОК", Left = 105, Top = 66, Width = 80, DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "Отмена", Left = 192, Top = 66, Width = 80, DialogResult = DialogResult.Cancel };

            ok.Click += (s, e) => result = tb.Text;
            cancel.Click += (s, e) => result = null;

            form.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
            form.AcceptButton = ok;
            form.CancelButton = cancel;
            Theme.Apply(form);
            form.ShowDialog();
            return result;
        }
    }
}
