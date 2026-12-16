using System.Drawing.Drawing2D;

namespace DualDsense.App.UI.Controls;

/// <summary>Item da barra lateral: ícone e nome; o selecionado ganha uma pílula com o degradê de destaque.</summary>
internal sealed class NavButton : Button
{
    private readonly Glyph _glyph;
    private bool _selected;
    private bool _hover;

    public NavButton(string text, Glyph glyph)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        _glyph = glyph;
        Text = text;
        Font = Theme.Body;
        Height = 40;
        Width = 176;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Margin = new Padding(0, 2, 0, 2);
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

        var pill = new RectangleF(2, 2, Width - 4, Height - 4);
        if (_selected)
        {
            using var path = Theme.RoundedRect(pill, 11);
            using var brush = Theme.AccentBrush(pill, 0);
            g.FillPath(brush, path);
        }
        else if (_hover)
        {
            using var path = Theme.RoundedRect(pill, 11);
            using var brush = new SolidBrush(Theme.SurfaceHover);
            g.FillPath(brush, path);
        }

        var color = _selected ? Theme.OnAccent : _hover ? Theme.Text : Theme.SubText;
        float icon = Height * 0.45f;
        Glyphs.Draw(g, _glyph, new RectangleF(16, (Height - icon) / 2, icon, icon), color);

        int textX = (int)(16 + icon + 12);
        TextRenderer.DrawText(g, Text, _selected ? Theme.BodyBold : Theme.Body, new Rectangle(textX, 0, Width - textX - 4, Height),
            color, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            using var ring = Theme.RoundedRect(RectangleF.Inflate(pill, -2.5f, -2.5f), 9);
            using var pen = new Pen(_selected ? Theme.OnAccent : Theme.Accent, 1.5f) { DashStyle = DashStyle.Dot };
            g.DrawPath(pen, ring);
        }
    }
}
