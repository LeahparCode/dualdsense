using System.Drawing.Drawing2D;

namespace DualDsense.App.UI.Controls;

/// <summary>
/// Botão arredondado desenhado à mão. O principal usa o degradê de destaque; os demais, uma superfície
/// discreta. Continua sendo um <see cref="Button"/> (teclado, foco e leitor de tela funcionam igual).
/// </summary>
internal sealed class PillButton : Button
{
    private bool _hover;
    private bool _down;

    public PillButton(string text, bool primary = false)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        Primary = primary;
        Text = text;
        Font = Theme.Body;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        BackColor = Theme.Surface;
        ForeColor = primary ? Theme.OnAccent : Theme.Text;
        Padding = new Padding(14, 6, 14, 6);
        Margin = new Padding(0, 4, 8, 4);
        Cursor = Cursors.Hand;
    }

    public bool Primary { get; }

    /// <summary>Ícone opcional à esquerda do texto.</summary>
    public Glyph? Glyph { get; set; }

    private int IconSpace => Glyph is null ? 0 : string.IsNullOrEmpty(Text) ? 16 : 24;

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font);
        return new Size(text.Width + Padding.Horizontal + IconSpace, Math.Max(text.Height + Padding.Vertical, 32));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.BackColorBehind(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        float radius = Width > Height * 1.5f ? rect.Height / 2 : 9;
        using var path = Theme.RoundedRect(rect, radius);

        if (Primary && Enabled)
        {
            using var fill = Theme.AccentBrush(rect, _down ? -0.12f : _hover ? 0.12f : 0);
            g.FillPath(fill, path);
        }
        else
        {
            var color = !Enabled ? Theme.Surface : _down ? Theme.Border : _hover ? Theme.Raised : Theme.SurfaceHover;
            using var fill = new SolidBrush(color);
            using var border = new Pen(_hover && Enabled ? Theme.Accent : Theme.Border);
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        var textColor = !Enabled ? Theme.SubText : Primary ? Theme.OnAccent : Theme.Text;
        var textSize = TextRenderer.MeasureText(Text, Font);
        int contentWidth = textSize.Width + IconSpace;
        int x = (Width - contentWidth) / 2;
        if (Glyph is { } glyph)
        {
            float size = 16;
            Glyphs.Draw(g, glyph, new RectangleF(x, (Height - size) / 2f, size, size), textColor);
            x += IconSpace;
        }

        if (!string.IsNullOrEmpty(Text))
        {
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x, 0, textSize.Width, Height), textColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        if (Focused && ShowFocusCues)
        {
            var ring = RectangleF.Inflate(rect, -2.5f, -2.5f);
            using var focusPath = Theme.RoundedRect(ring, Math.Max(2, radius - 2.5f));
            using var pen = new Pen(Primary ? Theme.OnAccent : Theme.Accent, 1.5f) { DashStyle = DashStyle.Dot };
            g.DrawPath(pen, focusPath);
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
        _down = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        _down = mevent.Button == MouseButtons.Left;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _down = false;
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }
}
