using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace P2PFileSharing;

static class Theme
{
    static readonly Color Back = Color.FromArgb(228, 230, 240);    // #E4E6F0
    static readonly Color Table = Color.FromArgb(244, 244, 244);   // #F4F4F4
    static readonly Color Header = Color.FromArgb(230, 230, 232);
    static readonly Color Line = Color.FromArgb(212, 212, 216);
    static readonly Color Smoke = Color.FromArgb(205, 205, 212);   // xám khói
    static readonly Color Sky = Color.FromArgb(165, 218, 252);     // xanh trời nhạt
    static readonly Color Dark = Color.FromArgb(15, 23, 42);

    public static void Apply(Form form)
    {
        form.BackColor = Back;
        Style(form);
    }

    static void Style(Control root)
    {
        foreach (Control c in root.Controls)
        {
            switch (c)
            {
                case GroupBox g: StyleGroup(g); break;
                case Button b:
                    bool folder = b.Text is "Chọn thư mục..." or "Mở thư mục";
                    StyleButton(b, folder ? Smoke : Sky);
                    if (b.Text == "Chọn thư mục...") b.Dock = DockStyle.Right;
                    if (b.Text == "TẢI FILE VỀ")
                    {
                        b.Parent!.Height = 56;
                        b.Parent.Padding = new Padding(0, 10, 0, 0);   // cách bảng 10px
                    }
                    break;
                case ListView lv: StyleList(lv); break;
                case TextBox t: t.BackColor = Table; t.ForeColor = Dark; break;
                case Panel or StatusStrip: c.BackColor = Back; break;
                case Label l when l.Dock == DockStyle.Fill: StylePath(l); break;
                case Label: c.ForeColor = Dark; break;
            }
            Style(c);
        }
    }

    static void StyleButton(Button b, Color color)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.Cursor = Cursors.Hand;
        b.Font = new Font(b.Font, FontStyle.Bold);
        if (b.Dock == DockStyle.None) { b.Top -= 2; b.Height += 4; }

        bool hover = false, down = false;
        b.MouseEnter += (_, _) => { hover = true; b.Invalidate(); };
        b.MouseLeave += (_, _) => { hover = false; down = false; b.Invalidate(); };
        b.MouseDown += (_, _) => { down = true; b.Invalidate(); };
        b.MouseUp += (_, _) => { down = false; b.Invalidate(); };

        b.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.Clear(b.Parent!.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var face = new Rectangle(2, down ? 3 : 1, b.Width - 6, b.Height - 6);

            if (b.Enabled && !down)
            {
                using var shadowPath = Round(new Rectangle(face.X + 1, face.Y + 3, face.Width, face.Height), 10);
                using var shadow = new SolidBrush(Color.FromArgb(70, 40, 50, 90));
                g.FillPath(shadow, shadowPath);
            }

            Color fill = !b.Enabled ? Color.FromArgb(214, 216, 224)
                       : hover ? ControlPaint.Light(color, 0.4f)
                       : color;
            using var path = Round(face, 10);
            using var brush = new SolidBrush(fill);
            g.FillPath(brush, path);

            Color text = b.Enabled ? Dark : Color.FromArgb(100, 105, 120);
            TextRenderer.DrawText(g, b.Text, b.Font, face, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
    }

    // Ô đường dẫn: một dòng, bo góc, rút gọn nếu quá dài
    static void StylePath(Label l)
    {
        l.Parent!.Height = 44;
        l.Parent.Padding = new Padding(4, 0, 4, 4);

        var tip = new ToolTip();
        l.MouseEnter += (_, _) => tip.SetToolTip(l, l.Text);
        l.Resize += (_, _) => l.Invalidate();

        l.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.Clear(Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var box = new Rectangle(1, 1, l.Width - 8, l.Height - 6);
            using var path = Round(box, 10);
            using var fill = new SolidBrush(Color.White);
            using var border = new Pen(Line);
            g.FillPath(fill, path);
            g.DrawPath(border, path);

            var text = Rectangle.Inflate(box, -8, 0);
            TextRenderer.DrawText(g, l.Text, l.Font, text, Dark,
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                TextFormatFlags.PathEllipsis);
        };
    }

    static GraphicsPath Round(Rectangle r, int radius)
    {
        int d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static void StyleList(ListView lv)
    {
        lv.BackColor = Table;
        lv.ForeColor = Dark;
        lv.GridLines = false;
        lv.OwnerDraw = true;

        foreach (ColumnHeader col in lv.Columns)
            if (col.Text == "K.Cỡ") col.Text = "Kích cỡ";

        lv.DrawItem += (_, e) => e.DrawDefault = true;
        lv.DrawSubItem += (_, e) => e.DrawDefault = true;
        lv.DrawColumnHeader += (_, e) =>
        {
            using var brush = new SolidBrush(Header);
            using var pen = new Pen(Line);
            e.Graphics.FillRectangle(brush, e.Bounds);
            e.Graphics.DrawLine(pen, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
            TextRenderer.DrawText(e.Graphics, e.Header!.Text, lv.Font, e.Bounds, Dark,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        };

        // Chia đều chiều rộng cho các cột
        void Fit()
        {
            int n = lv.Columns.Count;
            int w = lv.ClientSize.Width / n;
            if (w < 40) return;
            for (int i = 0; i < n; i++)
                lv.Columns[i].Width = i < n - 1 ? w : lv.ClientSize.Width - w * (n - 1);
            lv.Invalidate();
        }
        lv.ClientSizeChanged += (_, _) => Fit();

        var lines = new GridPainter(lv);
        lv.HandleCreated += (_, _) => { lines.AssignHandle(lv.Handle); Fit(); };
    }

    static void StyleGroup(GroupBox g)
    {
        g.BackColor = Back;
        g.ForeColor = Dark;

        var children = g.Controls.Cast<Control>().Select(k => (k, k.Font)).ToList();
        g.Font = new Font(g.Font, FontStyle.Bold);
        foreach (var (k, font) in children) k.Font = font;

        void RemoveNumber()
        {
            string title = Regex.Replace(g.Text, @"^\d+\.\s*", "");
            if (title != g.Text) g.Text = title;
            g.Invalidate();
        }
        g.TextChanged += (_, _) => RemoveNumber();
        g.Resize += (_, _) => g.Invalidate();
        RemoveNumber();

        // Khung với tiêu đề nằm giữa
        g.Paint += (_, e) =>
        {
            e.Graphics.Clear(Back);
            int h = g.Font.Height;
            using var pen = new Pen(Line);
            e.Graphics.DrawRectangle(pen, 0, h / 2, g.Width - 1, g.Height - h / 2 - 1);

            var size = TextRenderer.MeasureText(g.Text, g.Font);
            var area = new Rectangle((g.Width - size.Width) / 2, 0, size.Width, size.Height);
            TextRenderer.DrawText(e.Graphics, g.Text, g.Font, area, Dark, Back,
                TextFormatFlags.HorizontalCenter);
        };
    }

    // Vẽ dòng kẻ ngang và dọc cho bảng
    class GridPainter(ListView lv) : NativeWindow
    {
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr h, out RECT r);

        struct RECT { public int Left, Top, Right, Bottom; }

        int HeightOf(int rows) =>
            (int)((SendMessage(lv.Handle, 0x1040, rows, -1).ToInt64() >> 16) & 0xFFFF);

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != 0x000F) return;

            int row = (HeightOf(11) - HeightOf(1)) / 10;
            if (row <= 0) return;
            GetWindowRect(SendMessage(lv.Handle, 0x101F, 0, 0), out var header);
            int top = header.Bottom - header.Top;

            int y = lv.Items.Count > 0 && lv.TopItem != null
                ? lv.TopItem.Bounds.Bottom - 1
                : top + row - 1;

            using var g = Graphics.FromHwnd(lv.Handle);
            using var pen = new Pen(Line);
            for (; y < lv.ClientSize.Height; y += row)
                g.DrawLine(pen, 0, y, lv.ClientSize.Width, y);

            int x = 0;
            for (int i = 0; i < lv.Columns.Count - 1; i++)
            {
                x += lv.Columns[i].Width;
                g.DrawLine(pen, x - 1, top, x - 1, lv.ClientSize.Height);
            }
        }
    }
}