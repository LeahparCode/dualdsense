using System.Drawing.Drawing2D;

namespace DualDsense.App.UI.Controls;

/// <summary>Item da barra lateral.</summary>
internal sealed class NavButton : Button
{
    private bool _selected;
    private bool _hover;

    public NavButton(string text)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Text = text;
        Font = Theme.Body;
        Height = 38;
        Width = 176;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Margin = new Padding(0, 1, 0, 1);
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PageTab;
    }

    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            AccessibleDescription = value ? "selecionado" : null;
            Invalidate();
        }
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Sidebar);

        if (_selected || _hover)
        {
            using var path = Theme.RoundedRect(new RectangleF(4, 2, Width - 8, Height - 4), 8);
            using var brush = new SolidBrush(_selected ? Theme.SurfaceHover : Theme.Surface);
            g.FillPath(brush, path);
        }

        if (_selected)
        {
            using var accent = new SolidBrush(Theme.Accent);
            g.FillRectangle(accent, 4, 10, 3, Height - 20);
        }

        var textRect = new Rectangle(20, 0, Width - 24, Height);
        TextRenderer.DrawText(g, Text, _selected ? Theme.BodyBold : Theme.Body, textRect,
            _selected ? Theme.Text : Theme.SubText, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(Theme.Accent) { DashStyle = DashStyle.Dot };
            g.DrawRectangle(pen, 6, 4, Width - 13, Height - 9);
        }
    }
}
