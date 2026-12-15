using System;
using System.Drawing;
using System.Windows.Forms;

namespace BookStore
{
    public class SupportForm : Form
    {
        public SupportForm()
        {
            Text = "Поддержка";
            ClientSize = new Size(400, 220);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;

            var lblTitle = new Label
            {
                Text = "Поддержка",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                Left = 20,
                Top = 15,
                AutoSize = true
            };
            var lblText = new Label
            {
                Text = "Если у вас возникли вопросы или проблемы\nс работой приложения, напишите нам:\n\nsupport@bookstore.local",
                Left = 20,
                Top = 55,
                AutoSize = true
            };

            Controls.AddRange(new Control[] { lblTitle, lblText });
            Theme.Apply(this);
        }

        private void InitializeComponent()
        {

        }
    }
}
