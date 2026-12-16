using System.Drawing.Drawing2D;
using System.Globalization;

namespace DualDsense.App.UI.Controls;

/// <summary>
/// Controle deslizante leve, desenhado à mão, com rótulo e valor. Funciona com mouse, roda e teclado
/// (setas, Page Up/Down, Home/End) e se anuncia como "controle deslizante" para leitores de tela.
/// </summary>
internal sealed class FlatSlider : Control
{
    private const int TrackTop = 26;
    private double _value;
    private double _minimum;
    private double _maximum = 100;
    private bool _dragging;

    public FlatSlider()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
        TabStop = true;
        Height = 46;
        Width = 260;
        Font = Theme.Body;
        ForeColor = Theme.Text;
        BackColor = Color.Transparent;
        Margin = new Padding(0, 4, 12, 4);
        AccessibleRole = AccessibleRole.Slider;
        Cursor = Cursors.Hand;
    }

    public string Caption { get; set; } = string.Empty;

    public double Step { get; set; } = 1;

    /// <summary>Formata o valor exibido (ex.: v =&gt; $"{v}%").</summary>
    public Func<double, string>? Format { get; set; }

    public double Minimum
    {
        get => _minimum;
        set { _minimum = value; Value = _value; Invalidate(); }
    }

    public double Maximum
    {
        get => _maximum;
        set { _maximum = value; Value = _value; Invalidate(); }
    }

    public double Value
    {
        get => _value;
        set
        {
            double snapped = Snap(value);
            if (Math.Abs(snapped - _value) < 1e-9)
            {
                return;
            }

            _value = snapped;
            AccessibleDescription = FormatValue();
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Muda o valor sem disparar <see cref="ValueChanged"/> (usado ao carregar configurações).</summary>
    public void SetValueSilently(double value)
    {
        _value = Snap(value);
        AccessibleDescription = FormatValue();
        Invalidate();
    }

    public event EventHandler? ValueChanged;

    /// <summary>Disparado ao soltar o mouse ou a tecla, para quem só quer salvar no fim.</summary>
    public event EventHandler? ValueCommitted;

    private double Snap(double value)
    {
        value = Math.Clamp(value, _minimum, Math.Max(_minimum, _maximum));
        if (Step > 0)
        {
            value = _minimum + Math.Round((value - _minimum) / Step) * Step;
        }

        return Math.Round(Math.Clamp(value, _minimum, Math.Max(_minimum, _maximum)), 6);
    }

    private string FormatValue() =>
        Format?.Invoke(_value) ?? _value.ToString(Step < 1 ? "0.0" : "0", CultureInfo.CurrentCulture);

    private RectangleF TrackRect => new(10, TrackTop, Math.Max(1, Width - 20), 6);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        TextRenderer.DrawText(g, Caption, Font, new Point(0, 0), Theme.SubText);
        string valueText = FormatValue();
        var valueSize = TextRenderer.MeasureText(valueText, Theme.BodyBold);
        TextRenderer.DrawText(g, valueText, Theme.BodyBold, new Point(Width - valueSize.Width, 0), Enabled ? Theme.Text : Theme.SubText);

        var track = TrackRect;
        double range = _maximum - _minimum;
        float t = range <= 0 ? 0 : (float)((_value - _minimum) / range);
        float x = track.X + track.Width * t;
        float radius = track.Height / 2;

        using (var trackPath = Theme.RoundedRect(track, radius))
        using (var trackBrush = new SolidBrush(Theme.IsDark ? Theme.Raised : Theme.Border))
        {
            g.FillPath(trackBrush, trackPath);
        }

        if (x - track.X >= 1)
        {
            var filled = new RectangleF(track.X, track.Y, x - track.X, track.Height);
            using var fillPath = Theme.RoundedRect(filled, radius);
            if (Enabled)
            {
                using var fillBrush = Theme.AccentBrush(new RectangleF(track.X, track.Y, track.Width, track.Height), 0);
                g.FillPath(fillBrush, fillPath);
            }
            else
            {
                using var fillBrush = new SolidBrush(Theme.SubText);
                g.FillPath(fillBrush, fillPath);
            }
        }

        float knob = Focused || _dragging ? 18 : 16;
        var knobRect = new RectangleF(x - knob / 2, track.Y + track.Height / 2 - knob / 2, knob, knob);
        using (var halo = new SolidBrush(Color.FromArgb(Theme.IsDark ? 70 : 40, Enabled ? Theme.Accent : Theme.SubText)))
        {
            g.FillEllipse(halo, RectangleF.Inflate(knobRect, 3, 3));
        }

        using (var knobBrush = new SolidBrush(Enabled ? Color.White : Theme.SubText))
        using (var knobPen = new Pen(Enabled ? Theme.Accent : Theme.Border, 2))
        {
            g.FillEllipse(knobBrush, knobRect);
            g.DrawEllipse(knobPen, knobRect);
        }

        if (Focused && ShowFocusCues)
        {
            using var pen = new Pen(Theme.Accent, 1.5f) { DashStyle = DashStyle.Dot };
            g.DrawEllipse(pen, RectangleF.Inflate(knobRect, 5, 5));
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Enabled)
        {
            Focus();
            _dragging = true;
            Capture = true;
            SetFromMouse(e.X);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging)
        {
            SetFromMouse(e.X);
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
            ValueCommitted?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (Focused && Enabled)
        {
            Value += Math.Sign(e.Delta) * Math.Max(Step, 1e-6);
            ValueCommitted?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override bool IsInputKey(Keys keyData) =>
        keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        double big = Math.Max(Step, (_maximum - _minimum) / 10);
        double? next = e.KeyCode switch
        {
            Keys.Left or Keys.Down => _value - Step,
            Keys.Right or Keys.Up => _value + Step,
            Keys.PageDown => _value - big,
            Keys.PageUp => _value + big,
            Keys.Home => _minimum,
            Keys.End => _maximum,
            _ => null,
        };

        if (next is { } v && Enabled)
        {
            Value = v;
            ValueCommitted?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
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

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Invalidate();
    }

    private void SetFromMouse(int mouseX)
    {
        var track = TrackRect;
        double t = Math.Clamp((mouseX - track.X) / track.Width, 0, 1);
        Value = _minimum + t * (_maximum - _minimum);
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Caption = Text;
        AccessibleName = Text;
        Invalidate();
    }
}
