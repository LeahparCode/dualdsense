using System.Drawing.Drawing2D;

namespace DualDsense.App.UI.Controls;

/// <summary>
/// Chave liga/desliga no lugar da caixa de seleção. Continua sendo um <see cref="CheckBox"/>: espaço
/// alterna, e o leitor de tela anuncia "caixa de seleção, marcada/desmarcada".
/// </summary>
internal sealed class ToggleSwitch : CheckBox
{
    private const int TrackWidth = 36;
    private const int TrackHeight = 20;
    private const int Gap = 10;
    private bool _hover;

    public ToggleSwitch(string text)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        Text = text;
        Font = Theme.Body;
        ForeColor = Theme.Text;
        BackColor = Theme.Surface;
        AutoSize = true;
        Margin = new Padding(0, 5, 0, 5);
        Cursor = Cursors.Hand;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font);
        return new Size(TrackWidth + Gap + text.Width + 2, Math.Max(TrackHeight + 4, text.Height + 4));
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.Clear(Theme.BackColorBehind(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var track = new RectangleF(1, (Height - TrackHeight) / 2f, TrackWidth, TrackHeight);
        using var path = Theme.RoundedRect(track, TrackHeight / 2f);
        if (Checked && Enabled)
        {
            using var fill = Theme.AccentBrush(track, _hover ? 0.12f : 0);
            g.FillPath(fill, path);
        }
        else
        {
            using var fill = new SolidBrush(_hover && Enabled ? Theme.Raised : Theme.SurfaceHover);
            using var border = new Pen(Theme.Border);
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        float knob = TrackHeight - 6;
        float x = Checked ? track.Right - knob - 3 : track.X + 3;
        using (var knobBrush = new SolidBrush(Checked && Enabled ? Color.White : Theme.SubText))
        {
            g.FillEllipse(knobBrush, x, track.Y + 3, knob, knob);
        }

        var textRect = new Rectangle(TrackWidth + Gap, 0, Width - TrackWidth - Gap, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? Theme.Text : Theme.SubText,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            using var ring = Theme.RoundedRect(RectangleF.Inflate(track, 2.5f, 2.5f), TrackHeight / 2f + 2.5f);
            using var pen = new Pen(Theme.Accent, 1.5f) { DashStyle = DashStyle.Dot };
            g.DrawPath(pen, ring);
        }
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs eventargs)
    {
        base.OnMouseEnter(eventargs);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs eventargs)
    {
        base.OnMouseLeave(eventargs);
        _hover = false;
        Invalidate();
    }
}

/// <summary>Opção única com marcador redondo desenhado à mão, no mesmo estilo da chave.</summary>
internal sealed class OptionButton : RadioButton
{
    private const int Dot = 18;
    private const int Gap = 10;
    private bool _hover;

    public OptionButton(string text)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        Text = text;
        Font = Theme.Body;
        ForeColor = Theme.Text;
        BackColor = Theme.Surface;
        AutoSize = true;
        Margin = new Padding(0, 4, 0, 2);
        Cursor = Cursors.Hand;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font);
        return new Size(Dot + Gap + text.Width + 2, Math.Max(Dot + 6, text.Height + 4));
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.Clear(Theme.BackColorBehind(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var circle = new RectangleF(1, (Height - Dot) / 2f, Dot, Dot);
        if (Checked && Enabled)
        {
            using var fill = Theme.AccentBrush(circle, 0);
            g.FillEllipse(fill, circle);
            using var center = new SolidBrush(Color.White);
            g.FillEllipse(center, RectangleF.Inflate(circle, -5.5f, -5.5f));
        }
        else
        {
            using var fill = new SolidBrush(_hover && Enabled ? Theme.Raised : Theme.SurfaceHover);
            using var border = new Pen(_hover && Enabled ? Theme.Accent : Theme.Border, 1.5f);
            g.FillEllipse(fill, circle);
            g.DrawEllipse(border, circle);
        }

        var textRect = new Rectangle(Dot + Gap, 0, Width - Dot - Gap, Height);
        TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? Theme.Text : Theme.SubText,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(Theme.Accent, 1.5f) { DashStyle = DashStyle.Dot };
            g.DrawEllipse(pen, RectangleF.Inflate(circle, 2.5f, 2.5f));
        }
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        base.OnCheckedChanged(e);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs eventargs)
    {
        base.OnMouseEnter(eventargs);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs eventargs)
    {
        base.OnMouseLeave(eventargs);
        _hover = false;
        Invalidate();
    }
}
