using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace WaterRefillingStation.Forms
{
    // All the colors and small design touches are here, so they are easy to change.
    // Each screen calls Theme.Apply(this) right after InitializeComponent().
    // The Designer files are not changed, so the colors show when the app runs.
    internal static class Theme
    {
        // Water colors
        private static readonly Color DeepWater = Color.FromArgb(11, 79, 124);
        private static readonly Color TapBlue = Color.FromArgb(21, 115, 183);
        private static readonly Color Aqua = Color.FromArgb(54, 189, 208);
        private static readonly Color Foam = Color.FromArgb(234, 245, 251);
        private static readonly Color Ink = Color.FromArgb(18, 50, 74);
        private static readonly Color Muted = Color.FromArgb(78, 106, 125);
        private static readonly Color Line = Color.FromArgb(201, 224, 237);
        private static readonly Color Selected = Color.FromArgb(188, 229, 240);

        // Action colors
        private static readonly Color Teal = Color.FromArgb(14, 122, 138);
        private static readonly Color Green = Color.FromArgb(36, 122, 90);
        private static readonly Color Coral = Color.FromArgb(184, 59, 68);
        private static readonly Color Amber = Color.FromArgb(214, 142, 32);
        private static readonly Color Disabled = Color.FromArgb(214, 228, 236);

        // These sit inside the blue header, so they do not count as page content.
        private static readonly string[] HeaderControls = { "lblTitle", "lblWelcome", "btnUsers", "btnLogout" };

        public static void Apply(Form form)
        {
            form.BackColor = Foam;
            form.ForeColor = Ink;
            form.Icon = new Icon(typeof(Theme).Assembly.GetManifestResourceStream("app.ico"));

            StyleChildren(form);
            AddHeader(form);
        }

        private static void StyleChildren(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                if (control is Button button)
                {
                    StyleButton(button);
                }
                else if (control is DataGridView grid)
                {
                    StyleGrid(grid);
                }
                else if (control is GroupBox card)
                {
                    StyleCard(card);
                    StyleChildren(card);
                }
                else if (control is TextBox box)
                {
                    box.BorderStyle = BorderStyle.FixedSingle;
                    box.BackColor = Color.White;
                    box.ForeColor = Ink;
                }
                else if (control is NumericUpDown number)
                {
                    number.BorderStyle = BorderStyle.FixedSingle;
                }
                else if (control is Label label && label.ForeColor == SystemColors.GrayText)
                {
                    label.ForeColor = Muted;
                }
                else
                {
                    StyleChildren(control);
                }
            }
        }

        private static void StyleButton(Button button)
        {
            Color back = TapBlue;
            Color text = Color.White;
            Color border = TapBlue;

            switch (button.Name)
            {
                case "btnUpdate":
                    back = border = Teal;
                    break;
                case "btnDelete":
                    back = border = Coral;
                    break;
                case "btnMarkDelivered":
                    back = border = Green;
                    break;
                case "btnClear":
                case "btnExport":
                case "btnUsers":
                case "btnLogout":
                    back = Color.White;
                    text = DeepWater;
                    break;
                case "btnCustomers":
                case "btnDeliveries":
                case "btnPayments":
                case "btnSupplies":
                case "btnReports":
                    button.Font = new Font(button.Font.FontFamily, 9.75F, FontStyle.Bold);
                    break;
            }

            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.MouseOverBackColor = back == Color.White ? Selected : Darken(back, 0.12);
            button.FlatAppearance.MouseDownBackColor = back == Color.White ? Line : Darken(back, 0.24);
            button.Cursor = Cursors.Hand;

            // Greys the button out when it cannot be used.
            EventHandler paint = (s, e) =>
            {
                button.BackColor = button.Enabled ? back : Disabled;
                button.ForeColor = button.Enabled ? text : Muted;
                button.FlatAppearance.BorderColor = button.Enabled ? border : Disabled;
            };
            button.EnabledChanged += paint;
            paint(button, EventArgs.Empty);
        }

        private static Color Darken(Color color, double amount)
        {
            return Color.FromArgb(
                (int)(color.R * (1 - amount)),
                (int)(color.G * (1 - amount)),
                (int)(color.B * (1 - amount)));
        }

        private static void StyleGrid(DataGridView grid)
        {
            grid.EnableHeadersVisualStyles = false;
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.FixedSingle;
            grid.GridColor = Line;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.RowTemplate.Height = 24;

            DataGridViewCellStyle header = grid.ColumnHeadersDefaultCellStyle;
            header.BackColor = header.SelectionBackColor = DeepWater;
            header.ForeColor = header.SelectionForeColor = Color.White;
            header.Font = new Font(grid.Font, FontStyle.Bold);
            header.Padding = new Padding(0, 3, 0, 3);

            grid.DefaultCellStyle.BackColor = Color.White;
            grid.DefaultCellStyle.ForeColor = Ink;
            grid.DefaultCellStyle.SelectionBackColor = Selected;
            grid.DefaultCellStyle.SelectionForeColor = Ink;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(243, 250, 253);

            // The two dashboard lists are only for reading, so no row starts highlighted.
            if (grid.Name == "dgvPending" || grid.Name == "dgvLowStock")
                grid.DataBindingComplete += (s, e) => grid.ClearSelection();
        }

        // Turns a dashboard GroupBox into a white card with a colored edge.
        private static void StyleCard(GroupBox card)
        {
            Color edge = card.Name == "grpGallons" ? Aqua
                       : card.Name == "grpPending" ? TapBlue
                       : card.Name == "grpUnpaid" ? Amber
                       : Coral;

            card.BackColor = Color.White;
            card.ForeColor = DeepWater;
            card.Paint += (s, e) =>
            {
                e.Graphics.Clear(Color.White);
                using (var fill = new SolidBrush(edge))
                    e.Graphics.FillRectangle(fill, 0, 0, 6, card.Height);
                using (var pen = new Pen(Line))
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                TextRenderer.DrawText(e.Graphics, card.Text, card.Font, new Point(14, 8), Muted);
            };
        }

        // Blue band behind the screen title, with a wavy water line and a drop.
        private static void AddHeader(Form form)
        {
            if (!(form.Controls["lblTitle"] is Label title)) return;

            // The band ends just above the first control under the title.
            int height = form.Controls.Cast<Control>()
                .Where(c => !HeaderControls.Contains(c.Name))
                .Min(c => c.Top) - 13;

            int dropLeft = title.Left;
            foreach (string name in new[] { "lblTitle", "lblWelcome" })
            {
                if (form.Controls[name] is Label label)
                {
                    label.Left += 28;
                    label.BackColor = DeepWater;
                    label.ForeColor = name == "lblTitle" ? Color.White : Color.FromArgb(198, 232, 245);
                }
            }

            form.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int width = form.ClientSize.Width;

                PointF[] wave = Enumerable.Range(0, width / 4 + 2)
                    .Select(i => new PointF(i * 4, height + 3 + (float)(3 * Math.Sin(i * 4 * Math.PI / 45))))
                    .ToArray();

                using (var water = new SolidBrush(DeepWater))
                {
                    var band = new[] { new PointF(wave[wave.Length - 1].X, 0), new PointF(0, 0) };
                    g.FillPolygon(water, wave.Concat(band).ToArray());
                }
                using (var crest = new Pen(Aqua, 3) { LineJoin = LineJoin.Round })
                    g.DrawLines(crest, wave);

                DrawDrop(g, dropLeft, title.Top + title.Height / 2f - 12, 18, 24);
            };
            form.Resize += (s, e) => form.Invalidate();
        }

        private static void DrawDrop(Graphics g, float x, float y, float width, float height)
        {
            float radius = width / 2;
            float middle = x + radius;
            float low = y + height - radius;

            using (var path = new GraphicsPath())
            using (var fill = new SolidBrush(Aqua))
            using (var shine = new Pen(Color.White, 2) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                path.AddArc(x, low - radius, width, width, 0, 180);
                path.AddBezier(x, low, x, low - radius * 0.9f, middle - radius * 0.15f, y + radius * 0.5f, middle, y);
                path.AddBezier(middle, y, middle + radius * 0.15f, y + radius * 0.5f, x + width, low - radius * 0.9f, x + width, low);
                path.CloseFigure();

                g.FillPath(fill, path);
                g.DrawArc(shine, x + 4, low - radius + 4, width - 8, width - 8, 100, 70);
            }
        }
    }
}
