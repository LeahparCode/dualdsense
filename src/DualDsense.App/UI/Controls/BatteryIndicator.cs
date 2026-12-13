using System.Drawing.Drawing2D;
using DualDsense.Core.Protocol;

namespace DualDsense.App.UI.Controls;

/// <summary>
/// Bateria desenhada: o preenchimento acompanha a carga e muda de cor com o nível. Carregando,
/// aparece um raio e o preenchimento "sobe" em loop até 100 %, mostrando que está recebendo carga.
/// A animação só roda enquanto está carregando e visível.
/// </summary>
internal sealed class BatteryIndicator : Control
{
    private readonly System.Windows.Forms.Timer _animation = new() { Interval = 40 };
    private int _percent = -1;
    private BatteryStatus _status = BatteryStatus.Unknown;
    private float _phase;

    public BatteryIndicator(bool compact = false)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        Compact = compact;
        BackColor = Color.Transparent;
        Size = compact ? new Size(150, 22) : new Size(260, 40);
        Margin = new Padding(0, 4, 0, 4);
        AccessibleRole = AccessibleRole.Indicator;
        _animation.Tick += (_, _) =>
        {
            _phase = (_phase + 0.025f) % 1f;
            Invalidate();
        };
    }

    public bool Compact { get; }

    /// <summary>Texto extra depois do percentual (ex.: nome do controle na barra lateral).</summary>
    public string Suffix { get; set; } = string.Empty;

    public void SetLevel(int percent, BatteryStatus status)
    {
        if (percent == _percent && status == _status)
        {
            return;
        }

        _percent = percent;
        _status = status;
        AccessibleName = Describe();
        UpdateAnimation();
        Invalidate();
    }

    private bool Charging => _status == BatteryStatus.Charging;

    private string Describe() => _percent < 0
        ? "Bateria: lendo"
        : _status switch
        {
            BatteryStatus.Charging => $"Bateria {_percent}%, carregando",
            BatteryStatus.Full => "Bateria cheia",
            _ => $"Bateria {_percent}%",
        };

    private void UpdateAnimation()
    {
        bool run = Charging && Visible && IsHandleCreated;
        if (run != _animation.Enabled)
        {
            _animation.Enabled = run;
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        UpdateAnimation();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        UpdateAnimation();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float h = Compact ? 14 : 22;
        float w = Compact ? 28 : 46;
        float top = (Height - h) / 2f;
        var body = new RectangleF(1, top, w, h);
        float tipW = Compact ? 2.5f : 4f;
        var tip = new RectangleF(body.Right + 1, top + h * 0.3f, tipW, h * 0.4f);

        Color level = _percent < 0 ? Theme.SubText : _status == BatteryStatus.Full ? Theme.Good : Theme.BatteryColor(_percent);

        using (var outline = new Pen(Theme.SubText, Compact ? 1.4f : 1.8f))
        using (var path = Theme.RoundedRect(body, Compact ? 3 : 5))
        using (var tipBrush = new SolidBrush(Theme.SubText))
        {
            g.DrawPath(outline, path);
            g.FillRectangle(tipBrush, tip);
        }

        // Preenchimento: o nível atual, e carregando, uma faixa mais clara subindo do nível até 100 %.
        float pad = Compact ? 2.5f : 3.5f;
        var inner = RectangleF.Inflate(body, -pad, -pad);
        float fraction = Math.Clamp(_percent < 0 ? 0 : _percent / 100f, 0, 1);
        if (fraction > 0)
        {
            using var brush = new SolidBrush(level);
            using var fill = Theme.RoundedRect(inner with { Width = Math.Max(2, inner.Width * fraction) }, Compact ? 1.5f : 2.5f);
            g.FillPath(brush, fill);
        }

        if (Charging)
        {
            float from = inner.Width * fraction;
            float to = from + (inner.Width - from) * _phase;
            if (to > from + 0.5f)
            {
                using var glow = new SolidBrush(Color.FromArgb(110, level));
                g.FillRectangle(glow, inner.X + from, inner.Y, to - from, inner.Height);
            }

            DrawBolt(g, body);
        }

        string text = _percent < 0
            ? "Lendo…"
            : _status switch
            {
                BatteryStatus.Charging => $"{_percent}%  ·  carregando",
                BatteryStatus.Full => "100%  ·  carga completa",
                _ => $"{_percent}%",
            };
        if (Suffix.Length > 0)
        {
            text += "  ·  " + Suffix;
        }

        var font = Compact ? Theme.Small : Theme.BodyBold;
        var textRect = new Rectangle((int)(tip.Right + (Compact ? 6 : 10)), 0, Width - (int)tip.Right, Height);
        TextRenderer.DrawText(g, text, font, textRect, Compact ? Theme.Text : level,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }

    private void DrawBolt(Graphics g, RectangleF body)
    {
        float cx = body.X + body.Width / 2, cy = body.Y + body.Height / 2;
        float s = body.Height / 22f;
        PointF[] bolt =
        [
            new(cx + 2 * s, cy - 9 * s), new(cx - 5 * s, cy + 1 * s), new(cx - 0.5f * s, cy + 1 * s),
            new(cx - 2 * s, cy + 9 * s), new(cx + 5 * s, cy - 1 * s), new(cx + 0.5f * s, cy - 1 * s),
        ];
        using var fill = new SolidBrush(Theme.IsDark ? Color.White : Color.FromArgb(20, 24, 33));
        using var edge = new Pen(Theme.Surface, 1.2f * s);
        g.DrawPolygon(edge, bolt);
        g.FillPolygon(fill, bolt);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animation.Dispose();
        }

        base.Dispose(disposing);
    }
}
