using System;
using System.Drawing;
using System.Windows.Forms;

namespace PortfolioBacktester
{
    public class CardPanel : Panel
    {
        public Color BorderColor { get; set; }

        public CardPanel()
        {
            BorderColor = Color.FromArgb(226, 232, 240);
            BackColor = Color.White;
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(BorderColor))
            {
                Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
                e.Graphics.DrawRectangle(pen, rect);
            }
        }
    }

    public static class Ui
    {
        public static readonly Color Ink = Color.FromArgb(15, 23, 42);
        public static readonly Color Muted = Color.FromArgb(100, 116, 139);
        public static readonly Color Accent = Color.FromArgb(37, 99, 235);
        public static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
        public static readonly Color Page = Color.FromArgb(244, 246, 250);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color Positive = Color.FromArgb(4, 120, 87);
        public static readonly Color Negative = Color.FromArgb(185, 28, 28);
        public static readonly Color SoftBlue = Color.FromArgb(239, 246, 255);

        public static Button PrimaryButton(string text)
        {
            Button button = new Button();
            button.Text = text;
            button.AutoSize = false;
            button.Height = 36;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Accent;
            button.ForeColor = Color.White;
            button.Font = new Font("Segoe UI Semibold", 9.5f);
            button.Cursor = Cursors.Hand;
            button.Padding = new Padding(8, 0, 8, 0);
            button.MouseEnter += delegate { button.BackColor = AccentHover; };
            button.MouseLeave += delegate { button.BackColor = Accent; };
            return button;
        }

        public static Button SecondaryButton(string text)
        {
            Button button = new Button();
            button.Text = text;
            button.AutoSize = false;
            button.Height = 32;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Border;
            button.FlatAppearance.BorderSize = 1;
            button.BackColor = Color.White;
            button.ForeColor = Ink;
            button.Font = new Font("Segoe UI", 9f);
            button.Cursor = Cursors.Hand;
            button.Padding = new Padding(6, 0, 6, 0);
            button.MouseEnter += delegate { button.BackColor = Color.FromArgb(248, 250, 252); };
            button.MouseLeave += delegate { button.BackColor = Color.White; };
            return button;
        }

        public static Label Label(string text, float size, FontStyle style, Color color)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = true;
            label.Font = new Font("Segoe UI", size, style);
            label.ForeColor = color;
            return label;
        }

        public static Label SectionTitle(string text)
        {
            return Label(text, 12f, FontStyle.Bold, Ink);
        }

        public static Label MutedLabel(string text)
        {
            return Label(text, 9f, FontStyle.Regular, Muted);
        }

        public static void StyleGrid(DataGridView grid)
        {
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.None;
            grid.RowHeadersVisible = false;
            grid.EnableHeadersVisualStyles = false;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.ColumnHeadersHeight = 34;
            grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(71, 85, 105);
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9f);
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(248, 250, 252);
            grid.DefaultCellStyle.BackColor = Color.White;
            grid.DefaultCellStyle.ForeColor = Ink;
            grid.DefaultCellStyle.SelectionBackColor = SoftBlue;
            grid.DefaultCellStyle.SelectionForeColor = Ink;
            grid.DefaultCellStyle.Font = new Font("Segoe UI", 9.25f);
            grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.GridColor = Border;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.RowTemplate.Height = 32;
            grid.ShowCellToolTips = true;
        }
    }
}
