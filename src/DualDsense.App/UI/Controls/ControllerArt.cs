using System.Drawing.Drawing2D;
using DualDsense.Core.Graphics;
using DualDsense.Core.Protocol;

namespace DualDsense.App.UI.Controls;

public enum ControllerModel
{
    DualSense,
    DualShock4,
}

/// <summary>
/// Controle desenhado em vetor (arte própria, ver tools/controller_art.py), com os botões acendendo
/// ao vivo. Sem controle conectado, mostra o desenho apagado com uma dica.
/// </summary>
internal sealed class ControllerArt : Control
{
    private const float ArtWidth = 600;
    private const float ArtHeight = 330;

    private static readonly Dictionary<string, GraphicsPath> PathCache = [];

    private ControllerState _state = ControllerState.Neutral;
    private bool _connected;
    private Color _light = Color.FromArgb(47, 107, 255);
    private byte _playerLeds = PlayerLedPatterns.Player1;
    private ControllerModel _model = ControllerModel.DualSense;

    public ControllerArt()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Size = new Size(584, 320);
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Desenho do controle com os botões ao vivo";
    }

    public ControllerModel Model
    {
        get => _model;
        set
        {
            _model = value;
            Invalidate();
        }
    }

    public void Update(in ControllerState state, bool connected, Color lightbar, byte playerLeds)
    {
        if (connected == _connected && state == _state && lightbar == _light && playerLeds == _playerLeds)
        {
            return;
        }

        _state = state;
        _connected = connected;
        _light = lightbar;
        _playerLeds = playerLeds;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        float scale = Math.Min(Width / ArtWidth, (Height - 20) / ArtHeight);
        float offsetX = (Width - ArtWidth * scale) / 2;
        var saved = g.Save();
        g.TranslateTransform(offsetX, 4);
        g.ScaleTransform(scale, scale);

        int alpha = _connected ? 255 : 110;
        var s = _connected ? _state : ControllerState.Neutral;
        bool ds = _model == ControllerModel.DualSense;
        string prefix = ds ? "DualSense" : "DualShock4";

        DrawTriggers(g, s, alpha, ds);

        // Bumpers por trás do corpo.
        FillShape(g, Shape(prefix, "L1"), s.IsPressed(Buttons.L1) ? Theme.Accent : Theme.ControllerBody, alpha);
        FillShape(g, Shape(prefix, "R1"), s.IsPressed(Buttons.R1) ? Theme.Accent : Theme.ControllerBody, alpha);

        FillShape(g, Shape(prefix, "Body"), Theme.ControllerBody, alpha, outlineWidth: 2);
        if (ds)
        {
            FillShape(g, Shape(prefix, "Plate"), Theme.ControllerPlate, alpha, outline: false);
        }

        // Touchpad com os toques.
        var touchpadColor = s.IsPressed(Buttons.Touchpad) ? Theme.Accent : ds ? Blend(Theme.ControllerPlate, Color.White, 0.10f) : Blend(Theme.ControllerBody, Color.Black, 0.12f);
        var touchpad = Shape(prefix, "Touchpad");
        FillShape(g, touchpad, touchpadColor, alpha);
        DrawTouches(g, touchpad.GetBounds(), s, alpha);

        // Barra de luz com a cor de verdade (um pouco de brilho em volta).
        var light = _connected ? _light : Color.FromArgb(120, 128, 145);
        DrawLight(g, Shape(prefix, "LightLeft"), light, alpha);
        if (ds)
        {
            DrawLight(g, Shape(prefix, "LightRight"), light, alpha);
        }

        var onBody = Theme.IsDark ? Blend(Theme.ControllerBody, Color.Black, 0.18f) : Blend(Theme.ControllerBody, Color.Black, 0.07f);
        var onPlate = Blend(Theme.ControllerPlate, Color.White, 0.16f);
        var centerFill = ds ? onPlate : onBody;

        if (Spot(prefix, "Leds") is { } leds)
        {
            for (int i = 0; i < 5; i++)
            {
                bool lit = _connected && (_playerLeds & (1 << i)) != 0;
                using var brush = new SolidBrush(WithAlpha(lit ? Color.White : Color.FromArgb(70, 76, 92), alpha));
                g.FillEllipse(brush, leds.X + (i - 2) * 9 - 2.6f, leds.Y - 2.6f, 5.2f, 5.2f);
            }
        }

        DrawPill(g, Spot(prefix, "Create")!.Value, 8, 20, s.IsPressed(Buttons.Create), centerFill, alpha);
        DrawPill(g, Spot(prefix, "Options")!.Value, 8, 20, s.IsPressed(Buttons.Options), centerFill, alpha);

        DrawDPad(g, Spot(prefix, "Dpad")!.Value, s.DPad, onBody, alpha);
        DrawFace(g, Spot(prefix, "Face")!.Value, s, onBody, alpha);

        DrawStick(g, Spot(prefix, "Lstick")!.Value, s.LeftX, s.LeftY, s.IsPressed(Buttons.L3), centerFill, alpha);
        DrawStick(g, Spot(prefix, "Rstick")!.Value, s.RightX, s.RightY, s.IsPressed(Buttons.R3), centerFill, alpha);

        var ps = Spot(prefix, "Ps")!.Value;
        DrawCircleButton(g, ps, 11, s.IsPressed(Buttons.PS), centerFill, alpha, "PS", Theme.Small);
        if (Spot(prefix, "Mute") is { } mute)
        {
            DrawPill(g, mute, 22, 7, s.IsPressed(Buttons.Mute), centerFill, alpha);
        }

        g.Restore(saved);

        if (!_connected)
        {
            TextRenderer.DrawText(g, "Conecte um DualSense por cabo USB ou Bluetooth para testar.", Theme.Body,
                new Rectangle(0, Height - 26, Width, 22), Theme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    private static void DrawTriggers(Graphics g, in ControllerState s, int alpha, bool ds)
    {
        float y = ds ? 0 : -2;
        DrawTriggerBar(g, new RectangleF(100, y, 102, 13), "L2", s.L2, alpha);
        DrawTriggerBar(g, new RectangleF(398, y, 102, 13), "R2", s.R2, alpha);
    }

    private static void DrawTriggerBar(Graphics g, RectangleF rect, string label, byte value, int alpha)
    {
        using (var path = Theme.RoundedRect(rect, 6))
        using (var bg = new SolidBrush(WithAlpha(Theme.SurfaceHover, alpha)))
        using (var pen = new Pen(WithAlpha(Theme.Border, alpha)))
        {
            g.FillPath(bg, path);
            g.DrawPath(pen, path);
        }

        if (value > 0)
        {
            using var path = Theme.RoundedRect(rect with { Width = Math.Max(8, rect.Width * value / 255f) }, 6);
            using var fill = new SolidBrush(WithAlpha(Theme.Accent, alpha));
            g.FillPath(fill, path);
        }

        TextRenderer.DrawText(g, $"{label} {value}", Theme.Small, Rectangle.Round(rect with { Y = rect.Y - 1, Height = rect.Height + 2 }),
            WithAlpha(value > 140 ? Color.White : Theme.Text, alpha), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static void DrawTouches(Graphics g, RectangleF pad, in ControllerState s, int alpha)
    {
        foreach (var t in new[] { s.Touch1, s.Touch2 })
        {
            if (!t.Active)
            {
                continue;
            }

            float x = pad.X + pad.Width * t.X / TouchPoint.MaxX;
            float y = pad.Y + pad.Height * t.Y / TouchPoint.MaxY;
            using var brush = new SolidBrush(WithAlpha(Color.White, alpha));
            using var ring = new Pen(WithAlpha(Theme.Accent, alpha), 2);
            g.FillEllipse(brush, x - 6, y - 6, 12, 12);
            g.DrawEllipse(ring, x - 9, y - 9, 18, 18);
        }
    }

    private static void DrawLight(Graphics g, GraphicsPath path, Color color, int alpha)
    {
        using var glow = new Pen(Color.FromArgb(alpha / 4, color), 9) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var line = new Pen(WithAlpha(color, alpha), 4) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawPath(glow, path);
        g.DrawPath(line, path);
    }

    private static void DrawDPad(Graphics g, PointF c, DPad d, Color fill, int alpha)
    {
        bool up = d is DPad.Up or DPad.UpLeft or DPad.UpRight;
        bool down = d is DPad.Down or DPad.DownLeft or DPad.DownRight;
        bool left = d is DPad.Left or DPad.UpLeft or DPad.DownLeft;
        bool right = d is DPad.Right or DPad.UpRight or DPad.DownRight;
        DrawKey(g, new RectangleF(c.X - 12, c.Y - 40, 24, 24), "▲", up, fill, alpha);
        DrawKey(g, new RectangleF(c.X - 12, c.Y + 16, 24, 24), "▼", down, fill, alpha);
        DrawKey(g, new RectangleF(c.X - 40, c.Y - 12, 24, 24), "◀", left, fill, alpha);
        DrawKey(g, new RectangleF(c.X + 16, c.Y - 12, 24, 24), "▶", right, fill, alpha);
    }

    private static void DrawFace(Graphics g, PointF c, in ControllerState s, Color fill, int alpha)
    {
        DrawCircleButton(g, new PointF(c.X, c.Y - 28), 13, s.IsPressed(Buttons.Triangle), fill, alpha, "△", Theme.Body);
        DrawCircleButton(g, new PointF(c.X, c.Y + 28), 13, s.IsPressed(Buttons.Cross), fill, alpha, "✕", Theme.Body);
        DrawCircleButton(g, new PointF(c.X - 28, c.Y), 13, s.IsPressed(Buttons.Square), fill, alpha, "□", Theme.Body);
        DrawCircleButton(g, new PointF(c.X + 28, c.Y), 13, s.IsPressed(Buttons.Circle), fill, alpha, "○", Theme.Body);
    }

    private static void DrawStick(Graphics g, PointF c, byte x, byte y, bool pressed, Color fill, int alpha)
    {
        const float baseRadius = 30;
        using (var bg = new SolidBrush(WithAlpha(fill, alpha)))
        using (var edge = new Pen(WithAlpha(pressed ? Theme.Accent : Theme.Border, alpha), pressed ? 3 : 1.5f))
        {
            g.FillEllipse(bg, c.X - baseRadius, c.Y - baseRadius, baseRadius * 2, baseRadius * 2);
            g.DrawEllipse(edge, c.X - baseRadius, c.Y - baseRadius, baseRadius * 2, baseRadius * 2);
        }

        float dx = (x - 127.5f) / 127.5f * 12;
        float dy = (y - 127.5f) / 127.5f * 12;
        using var cap = new SolidBrush(WithAlpha(pressed ? Theme.Accent : Blend(fill, Color.White, 0.55f), alpha));
        g.FillEllipse(cap, c.X + dx - 17, c.Y + dy - 17, 34, 34);
        using var ring = new Pen(WithAlpha(Blend(fill, Color.Black, 0.2f), alpha), 1.5f);
        g.DrawEllipse(ring, c.X + dx - 12, c.Y + dy - 12, 24, 24);
    }

    private static void DrawKey(Graphics g, RectangleF rect, string glyph, bool pressed, Color fill, int alpha)
    {
        using var path = Theme.RoundedRect(rect, 5);
        using var brush = new SolidBrush(WithAlpha(pressed ? Theme.Accent : fill, alpha));
        using var edge = new Pen(WithAlpha(Theme.Border, alpha));
        g.FillPath(brush, path);
        g.DrawPath(edge, path);
        TextRenderer.DrawText(g, glyph, Theme.Small, Rectangle.Round(rect), WithAlpha(pressed ? Color.White : Theme.SubText, alpha),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static void DrawCircleButton(Graphics g, PointF c, float r, bool pressed, Color fill, int alpha, string glyph, Font font)
    {
        var rect = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
        using var brush = new SolidBrush(WithAlpha(pressed ? Theme.Accent : fill, alpha));
        using var edge = new Pen(WithAlpha(Theme.Border, alpha));
        g.FillEllipse(brush, rect);
        g.DrawEllipse(edge, rect);
        var textColor = pressed ? Color.White : Blend(fill, Theme.IsDark ? Color.White : Color.Black, 0.6f);
        TextRenderer.DrawText(g, glyph, font, Rectangle.Round(RectangleF.Inflate(rect, 4, 4)), WithAlpha(textColor, alpha),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    private static void DrawPill(Graphics g, PointF c, float w, float h, bool pressed, Color fill, int alpha)
    {
        var rect = new RectangleF(c.X - w / 2, c.Y - h / 2, w, h);
        using var path = Theme.RoundedRect(rect, Math.Min(w, h) / 2);
        using var brush = new SolidBrush(WithAlpha(pressed ? Theme.Accent : fill, alpha));
        using var edge = new Pen(WithAlpha(Theme.Border, alpha));
        g.FillPath(brush, path);
        g.DrawPath(edge, path);
    }

    private static void FillShape(Graphics g, GraphicsPath path, Color fill, int alpha, bool outline = true, float outlineWidth = 1.5f)
    {
        using var brush = new SolidBrush(WithAlpha(fill, alpha));
        g.FillPath(brush, path);
        if (outline)
        {
            using var pen = new Pen(WithAlpha(Theme.Border, alpha), outlineWidth);
            g.DrawPath(pen, path);
        }
    }

    private static GraphicsPath Shape(string prefix, string name)
    {
        string key = prefix + name;
        if (PathCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        string data = ControllerShapes.Paths.TryGetValue(key, out var d) ? d : string.Empty;
        var path = ToGraphicsPath(data);
        PathCache[key] = path;
        return path;
    }

    private static PointF? Spot(string prefix, string name) =>
        ControllerShapes.Points.TryGetValue(prefix + name, out var p) ? p : null;

    private static GraphicsPath ToGraphicsPath(string data)
    {
        var path = new GraphicsPath();
        PointF current = default;
        foreach (var c in SvgPath.Parse(data))
        {
            switch (c.Kind)
            {
                case PathCommandKind.MoveTo:
                    path.StartFigure();
                    current = new PointF(c.X, c.Y);
                    break;
                case PathCommandKind.LineTo:
                    path.AddLine(current, new PointF(c.X, c.Y));
                    current = new PointF(c.X, c.Y);
                    break;
                case PathCommandKind.CubicTo:
                    path.AddBezier(current, new PointF(c.X1, c.Y1), new PointF(c.X2, c.Y2), new PointF(c.X, c.Y));
                    current = new PointF(c.X, c.Y);
                    break;
                case PathCommandKind.QuadTo:
                    // Quadrática vira cúbica equivalente.
                    var q = new PointF(c.X1, c.Y1);
                    var end = new PointF(c.X, c.Y);
                    var c1 = new PointF(current.X + 2f / 3 * (q.X - current.X), current.Y + 2f / 3 * (q.Y - current.Y));
                    var c2 = new PointF(end.X + 2f / 3 * (q.X - end.X), end.Y + 2f / 3 * (q.Y - end.Y));
                    path.AddBezier(current, c1, c2, end);
                    current = end;
                    break;
                case PathCommandKind.Close:
                    path.CloseFigure();
                    break;
            }
        }

        return path;
    }

    private static Color WithAlpha(Color c, int alpha) => Color.FromArgb(alpha * c.A / 255, c.R, c.G, c.B);

    private static Color Blend(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
}
