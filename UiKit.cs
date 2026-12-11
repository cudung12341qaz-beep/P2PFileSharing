using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace P2PFileSharing;

// Bảng màu dùng chung cho giao diện
internal static class UiColors
{
    public static readonly Color Page = Color.FromArgb(243, 244, 248);
    public static readonly Color Header = Color.FromArgb(23, 28, 46);
    public static readonly Color Accent = Color.FromArgb(79, 70, 229);
    public static readonly Color AccentHover = Color.FromArgb(99, 102, 241);
    public static readonly Color AccentDark = Color.FromArgb(67, 56, 202);
    public static readonly Color Danger = Color.FromArgb(198, 40, 40);
    public static readonly Color DangerHover = Color.FromArgb(220, 60, 60);
    public static readonly Color Ink = Color.FromArgb(27, 33, 51);
    public static readonly Color SoftBlack = Color.FromArgb(46, 51, 64);       // đen nhạt cho tiêu đề
    public static readonly Color Card = Color.FromArgb(228, 230, 240);         // #E4E6F0 nền thẻ
    public static readonly Color Line = Color.FromArgb(227, 230, 239);         // viền thẻ
    public static readonly Color Table = Color.FromArgb(241, 247, 248);        // #F1F7F8 nền bảng
    public static readonly Color TableLine = Color.FromArgb(214, 223, 230);    // dòng kẻ ngang
    public static readonly Color HeadBg = Color.FromArgb(238, 240, 250);       // nền tiêu đề cột
    public static readonly Color Select = Color.FromArgb(224, 231, 255);       // dòng đang chọn
    public static readonly Color Button = Color.FromArgb(201, 221, 244);       // #C9DDF4 nút
    public static readonly Color ButtonHover = Color.FromArgb(180, 206, 238);
    public static readonly Color ButtonText = Color.FromArgb(31, 42, 68);
    public static readonly Color LogBg = Color.FromArgb(47, 54, 86);
}

internal static class Gfx
{
    // Hình chữ nhật bo góc
    public static GraphicsPath Round(Rectangle r, int radius)
    {
        int d = Math.Max(2, radius * 2);
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

// Thẻ trắng bo góc chứa mỗi khu vực
internal class CardPanel : Panel
{
    public CardPanel()
    {
        DoubleBuffered = true;
        BackColor = UiColors.Card;
        Padding = new Padding(16, 6, 16, 16);
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? UiColors.Page);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Gfx.Round(new Rectangle(0, 0, Width - 1, Height - 1), 12);
        using var fill = new SolidBrush(UiColors.Card);
        using var pen = new Pen(UiColors.Line);
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }
}

// Nút bo góc, đổi màu khi rê chuột
internal class RoundButton : Control
{
    private bool _hover, _down;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Fill { get; set; } = UiColors.Button;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverFill { get; set; } = UiColors.ButtonHover;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 8;

    public RoundButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI Semibold", 9.5f);
        ForeColor = UiColors.ButtonText;
        Size = new Size(120, 38);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var color = !Enabled ? Color.FromArgb(199, 203, 225) : _hover ? HoverFill : Fill;
        if (_down && Enabled) color = ControlPaint.Dark(color, 0.1f);
        using var path = Gfx.Round(new Rectangle(0, 0, Width - 1, Height - 1), Radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, ForeColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

// Ô hiển thị đường dẫn, bo tròn hai đầu
internal class PillLabel : Control
{
    public PillLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Font = new Font("Consolas", 9.5f);
        ForeColor = UiColors.AccentDark;
        Height = 38;
    }

    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Color.White);
        if (Width < Height || Height < 4) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Gfx.Round(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2);
        using var fill = new SolidBrush(Color.FromArgb(248, 249, 254));
        using var pen = new Pen(Color.FromArgb(199, 203, 240));
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
        var textRect = new Rectangle(16, 0, Width - 32, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, ForeColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }
}

// Thanh tiến trình phẳng, bo tròn
internal class FlatProgress : Control
{
    private int _value;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set { _value = Math.Clamp(value, 0, 100); Invalidate(); }
    }

    public FlatProgress()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 12;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Color.White);
        if (Width < Height || Height < 4) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var track = Gfx.Round(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2))
        using (var trackBrush = new SolidBrush(UiColors.Table))
            g.FillPath(trackBrush, track);
        if (_value <= 0) return;
        int w = Math.Max(Height, (int)((Width - 1) * _value / 100.0));
        using var bar = Gfx.Round(new Rectangle(0, 0, w, Height - 1), Height / 2);
        using var barBrush = new SolidBrush(UiColors.Accent);
        g.FillPath(barBrush, bar);
    }
}

// Ô nhập chữ bo góc
internal class RoundBox : Panel
{
    private readonly TextBox _inner;

    public RoundBox(TextBox inner)
    {
        _inner = inner;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        var fill = Color.FromArgb(248, 249, 254);
        BackColor = fill;
        _inner.BorderStyle = BorderStyle.None;
        _inner.BackColor = fill;
        Controls.Add(_inner);
        Click += (_, _) => _inner.Focus();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        _inner.SetBounds(12, Math.Max(0, (Height - _inner.Height) / 2), Math.Max(10, Width - 24), _inner.Height);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Color.White);
        if (Width < 4 || Height < 4) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Gfx.Round(new Rectangle(0, 0, Width - 1, Height - 1), 8);
        using var fill = new SolidBrush(BackColor);
        using var pen = new Pen(Color.FromArgb(199, 203, 240));
        g.FillPath(fill, path);
        g.DrawPath(pen, path);
    }
}

// Bảng có dòng kẻ ngang chia đều, vừa khít chiều cao, không thừa nửa hàng ở cuối
internal class LinedGrid : DataGridView
{
    private const int MinRow = 34;
    private int[] _edges = Array.Empty<int>();
    private bool _busy;

    public LinedGrid()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    private int HeaderH => ColumnHeadersVisible ? ColumnHeadersHeight : 0;

    private void Relayout()
    {
        if (_busy) return;
        int avail = ClientSize.Height - HeaderH;
        if (avail <= 0) return;
        _busy = true;
        try
        {
            int n = Math.Max(1, avail / MinRow);          // số hàng vừa trong bảng
            _edges = new int[n + 1];
            for (int i = 0; i <= n; i++)
                _edges[i] = (int)Math.Round(avail * (double)i / n);
            RowTemplate.Height = _edges[1] - _edges[0];
            for (int i = 0; i < Rows.Count && i < n; i++)
                Rows[i].Height = _edges[i + 1] - _edges[i];
        }
        finally { _busy = false; }
        Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Relayout(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Relayout(); }
    protected override void OnRowsAdded(DataGridViewRowsAddedEventArgs e) { base.OnRowsAdded(e); Relayout(); }
    protected override void OnRowsRemoved(DataGridViewRowsRemovedEventArgs e) { base.OnRowsRemoved(e); Relayout(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(GridColor);
        // Kẻ các hàng còn trống; đường cuối cùng nằm sát đáy bảng
        for (int k = Rows.Count + 1; k < _edges.Length; k++)
        {
            int y = HeaderH + _edges[k] - 1;
            e.Graphics.DrawLine(pen, 0, y, ClientSize.Width, y);
        }
    }
}