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
/// ao vivo. Símbolos e setas são formas geométricas, não letras: ficam centralizados em qualquer escala.
/// Sem controle conectado, mostra o desenho esmaecido com uma dica.
/// </summary>
internal sealed class ControllerArt : Control
{
    private static readonly Dictionary<string, GraphicsPath> PathCache = [];

    // Cores dos símbolos do DualShock 4 (o DualSense usa cinza).
    private static readonly Color TriangleColor = Color.FromArgb(64, 190, 160);
    private static readonly Color CircleColor = Color.FromArgb(232, 88, 100);
    private static readonly Color CrossColor = Color.FromArgb(96, 140, 238);
    private static readonly Color SquareColor = Color.FromArgb(216, 120, 186);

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
        Size = new Size(584, 330);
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

    private bool IsDualSense => _model == ControllerModel.DualSense;

    private string Prefix => IsDualSense ? "DualSense" : "DualShock4";

    // Cores do corpo por modelo: DualSense branco (ou cinza claro no tema escuro), DualShock 4 preto.
    private Color BodyColor => IsDualSense
        ? Theme.ControllerBody
        : Theme.IsDark ? Color.FromArgb(48, 54, 68) : Color.FromArgb(44, 48, 58);

    private Color ButtonColor => IsDualSense
        ? Blend(Theme.ControllerBody, Theme.IsDark ? Color.White : Color.Black, Theme.IsDark ? 0.10f : 0.06f)
        : Color.FromArgb(62, 68, 84);

    private Color ButtonEdge => IsDualSense ? Theme.Border : Color.FromArgb(84, 92, 110);

    private Color DarkPart => IsDualSense ? Theme.ControllerPlate : Color.FromArgb(30, 33, 41);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        float scale = Math.Min(Width / ControllerShapes.Width, (Height - 24) / ControllerShapes.Height);
        float offsetX = (Width - ControllerShapes.Width * scale) / 2;
        var saved = g.Save();
        g.TranslateTransform(offsetX, 2);
        g.ScaleTransform(scale, scale);

        int alpha = _connected ? 255 : 175;
        var s = _connected ? _state : ControllerState.Neutral;
        string p = Prefix;

        DrawTriggerBar(g, new RectangleF(56, 0, 104, 14), "L2", s.L2, alpha);
        DrawTriggerBar(g, new RectangleF(440, 0, 104, 14), "R2", s.R2, alpha);

        // Bumpers por trás do corpo.
        FillShape(g, Shape(p, "L1"), s.IsPressed(Buttons.L1) ? Theme.Accent : BodyColor, ButtonEdge, alpha);
        FillShape(g, Shape(p, "R1"), s.IsPressed(Buttons.R1) ? Theme.Accent : BodyColor, ButtonEdge, alpha);

        var body = Shape(p, "Body");
        FillShape(g, body, BodyColor, ButtonEdge, alpha, 2);

        // Parte preta do DualSense, recortada pelo contorno do corpo.
        if (IsDualSense)
        {
            var beforeClip = g.Save();
            g.SetClip(body, CombineMode.Intersect);
            using (var plate = new SolidBrush(WithAlpha(DarkPart, alpha)))
            {
                g.FillPath(plate, Shape(p, "Plate"));
            }

            g.Restore(beforeClip);
            using var edge = new Pen(WithAlpha(ButtonEdge, alpha), 2);
            g.DrawPath(edge, body);
        }

        // Rebaixos redondos do DualShock 4.
        foreach (string recess in new[] { "RecessLeft", "RecessRight" })
        {
            if (Spot(p, recess) is { } r)
            {
                using var brush = new SolidBrush(WithAlpha(DarkPart, alpha));
                g.FillEllipse(brush, r.X - 50, r.Y - 50, 100, 100);
            }
        }

        // Touchpad e toques.
        var touchpad = Shape(p, "Touchpad");
        var touchpadColor = s.IsPressed(Buttons.Touchpad) ? Theme.Accent
            : IsDualSense ? Blend(Theme.ControllerBody, Theme.IsDark ? Color.White : Color.Black, 0.05f)
            : DarkPart;
        FillShape(g, touchpad, touchpadColor, ButtonEdge, alpha);
        DrawTouches(g, touchpad.GetBounds(), s, alpha);

        // Barra de luz na cor de verdade.
        var light = _connected ? _light : Color.FromArgb(120, 128, 145);
        DrawLight(g, Shape(p, "LightLeft"), light, alpha);
        DrawLight(g, Shape(p, "LightRight"), light, alpha);

        if (Spot(p, "Leds") is { } leds)
        {
            for (int i = 0; i < 5; i++)
            {
                bool lit = _connected && (_playerLeds & (1 << i)) != 0;
                using var brush = new SolidBrush(WithAlpha(lit ? Color.White : Color.FromArgb(70, 76, 92), alpha));
                g.FillEllipse(brush, leds.X + (i - 2) * 9 - 2.4f, leds.Y - 2.4f, 4.8f, 4.8f);
            }
        }

        if (Spot(p, "Speaker") is { } speaker)
        {
            using var slit = new SolidBrush(WithAlpha(Color.FromArgb(18, 20, 26), alpha));
            for (int k = -1; k <= 1; k++)
            {
                g.FillRectangle(slit, speaker.X - 12, speaker.Y + k * 6 - 1, 24, 2);
            }
        }

        DrawPill(g, Spot(p, "Create")!.Value, 8, 18, s.IsPressed(Buttons.Create), ButtonColor, alpha);
        DrawPill(g, Spot(p, "Options")!.Value, 8, 18, s.IsPressed(Buttons.Options), ButtonColor, alpha);

        DrawDPad(g, Spot(p, "Dpad")!.Value, s.DPad, alpha);
        DrawFace(g, Spot(p, "Face")!.Value, s, alpha);

        DrawStick(g, Spot(p, "Lstick")!.Value, s.LeftX, s.LeftY, s.IsPressed(Buttons.L3), alpha);
        DrawStick(g, Spot(p, "Rstick")!.Value, s.RightX, s.RightY, s.IsPressed(Buttons.R3), alpha);

        DrawPsButton(g, Spot(p, "Ps")!.Value, s.IsPressed(Buttons.PS), alpha);
        if (Spot(p, "Mute") is { } mute)
        {
            DrawPill(g, mute, 20, 6, s.IsPressed(Buttons.Mute), Color.FromArgb(52, 57, 70), alpha);
        }

        g.Restore(saved);

        if (!_connected)
        {
            TextRenderer.DrawText(g, "Conecte um DualSense por cabo USB ou Bluetooth para testar.", Theme.Body,
                new Rectangle(0, Height - 24, Width, 22), Theme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    private static void DrawTriggerBar(Graphics g, RectangleF rect, string label, byte value, int alpha)
    {
        using (var path = Theme.RoundedRect(rect, 7))
        using (var bg = new SolidBrush(WithAlpha(Theme.SurfaceHover, alpha)))
        using (var pen = new Pen(WithAlpha(Theme.Border, alpha)))
        {
            g.FillPath(bg, path);
            g.DrawPath(pen, path);
        }

        if (value > 0)
        {
            using var path = Theme.RoundedRect(rect with { Width = Math.Max(10, rect.Width * value / 255f) }, 7);
            using var fill = new SolidBrush(WithAlpha(Theme.Accent, alpha));
            g.FillPath(fill, path);
        }

        DrawCenteredText(g, $"{label}  {value}", Theme.Small, rect, value > 140 ? Color.White : Theme.Text, alpha);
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
            using var brush = new SolidBrush(WithAlpha(Theme.Accent, alpha));
            using var ring = new Pen(WithAlpha(Color.White, alpha), 2);
            g.FillEllipse(brush, x - 7, y - 7, 14, 14);
            g.DrawEllipse(ring, x - 7, y - 7, 14, 14);
        }
    }

    private static void DrawLight(Graphics g, GraphicsPath path, Color color, int alpha)
    {
        if (path.PointCount == 0)
        {
            return;
        }

        using var glow = new Pen(Color.FromArgb(alpha / 4, color), 10) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var line = new Pen(WithAlpha(color, alpha), 4) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawPath(glow, path);
        g.DrawPath(line, path);
    }

    private void DrawDPad(Graphics g, PointF c, DPad d, int alpha)
    {
        bool up = d is DPad.Up or DPad.UpLeft or DPad.UpRight;
        bool right = d is DPad.Right or DPad.UpRight or DPad.DownRight;
        bool down = d is DPad.Down or DPad.DownLeft or DPad.DownRight;
        bool left = d is DPad.Left or DPad.UpLeft or DPad.DownLeft;
        DrawArrowKey(g, c, 0, up, alpha);
        DrawArrowKey(g, c, 1, right, alpha);
        DrawArrowKey(g, c, 2, down, alpha);
        DrawArrowKey(g, c, 3, left, alpha);
    }

    /// <summary>Uma seta do direcional: retângulo com a ponta virada para o centro, girado em quartos de volta.</summary>
    private void DrawArrowKey(Graphics g, PointF c, int quarter, bool pressed, int alpha)
    {
        PointF[] key = [new(-11, -38), new(11, -38), new(11, -17), new(0, -7), new(-11, -17)];
        PointF[] mark = [new(0, -31), new(-5, -24), new(5, -24)];
        Rotate(key, c, quarter);
        Rotate(mark, c, quarter);

        using var path = new GraphicsPath();
        path.AddPolygon(key);
        using var fill = new SolidBrush(WithAlpha(pressed ? Theme.Accent : ButtonColor, alpha));
        using var edge = new Pen(WithAlpha(ButtonEdge, alpha), 1.2f) { LineJoin = LineJoin.Round };
        g.FillPath(fill, path);
        g.DrawPath(edge, path);

        using var markBrush = new SolidBrush(WithAlpha(pressed ? Color.White : SymbolGray(), alpha));
        g.FillPolygon(markBrush, mark);
    }

    private void DrawFace(Graphics g, PointF c, in ControllerState s, int alpha)
    {
        const float spacing = 30;
        DrawFaceButton(g, new PointF(c.X, c.Y - spacing), s.IsPressed(Buttons.Triangle), FaceSymbol.Triangle, alpha);
        DrawFaceButton(g, new PointF(c.X + spacing, c.Y), s.IsPressed(Buttons.Circle), FaceSymbol.Circle, alpha);
        DrawFaceButton(g, new PointF(c.X, c.Y + spacing), s.IsPressed(Buttons.Cross), FaceSymbol.Cross, alpha);
        DrawFaceButton(g, new PointF(c.X - spacing, c.Y), s.IsPressed(Buttons.Square), FaceSymbol.Square, alpha);
    }

    private enum FaceSymbol
    {
        Triangle,
        Circle,
        Cross,
        Square,
    }

    private void DrawFaceButton(Graphics g, PointF c, bool pressed, FaceSymbol symbol, int alpha)
    {
        const float r = 13.5f;
        using (var fill = new SolidBrush(WithAlpha(pressed ? Theme.Accent : ButtonColor, alpha)))
        using (var edge = new Pen(WithAlpha(ButtonEdge, alpha), 1.2f))
        {
            g.FillEllipse(fill, c.X - r, c.Y - r, r * 2, r * 2);
            g.DrawEllipse(edge, c.X - r, c.Y - r, r * 2, r * 2);
        }

        Color color = pressed ? Color.White : IsDualSense ? SymbolGray() : symbol switch
        {
            FaceSymbol.Triangle => TriangleColor,
            FaceSymbol.Circle => CircleColor,
            FaceSymbol.Cross => CrossColor,
            _ => SquareColor,
        };

        using var pen = new Pen(WithAlpha(color, alpha), 1.8f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        switch (symbol)
        {
            case FaceSymbol.Triangle:
                g.DrawPolygon(pen, [new PointF(c.X, c.Y - 6), new PointF(c.X + 6, c.Y + 4.5f), new PointF(c.X - 6, c.Y + 4.5f)]);
                break;
            case FaceSymbol.Circle:
                g.DrawEllipse(pen, c.X - 5.5f, c.Y - 5.5f, 11, 11);
                break;
            case FaceSymbol.Cross:
                g.DrawLine(pen, c.X - 5, c.Y - 5, c.X + 5, c.Y + 5);
                g.DrawLine(pen, c.X + 5, c.Y - 5, c.X - 5, c.Y + 5);
                break;
            default:
                g.DrawRectangle(pen, c.X - 5, c.Y - 5, 10, 10);
                break;
        }
    }

    private void DrawStick(Graphics g, PointF c, byte x, byte y, bool pressed, int alpha)
    {
        const float wellRadius = 31;
        using (var well = new SolidBrush(WithAlpha(Color.FromArgb(17, 19, 26), alpha)))
        {
            g.FillEllipse(well, c.X - wellRadius, c.Y - wellRadius, wellRadius * 2, wellRadius * 2);
        }

        float dx = (x - 127.5f) / 127.5f * 10;
        float dy = (y - 127.5f) / 127.5f * 10;
        var cap = new RectangleF(c.X + dx - 20, c.Y + dy - 20, 40, 40);
        using (var capFill = new SolidBrush(WithAlpha(pressed ? Theme.Accent : Color.FromArgb(44, 48, 60), alpha)))
        using (var capEdge = new Pen(WithAlpha(pressed ? Color.White : Color.FromArgb(92, 100, 118), alpha), 1.5f))
        {
            g.FillEllipse(capFill, cap);
            g.DrawEllipse(capEdge, cap);
        }

        // Borda de borracha do analógico.
        using var ring = new Pen(WithAlpha(Color.FromArgb(70, 76, 92), alpha), 1.2f);
        g.DrawEllipse(ring, RectangleF.Inflate(cap, -6, -6));
    }

    private static void DrawPsButton(Graphics g, PointF c, bool pressed, int alpha)
    {
        const float r = 10;
        var rect = new RectangleF(c.X - r, c.Y - r, r * 2, r * 2);
        using var fill = new SolidBrush(WithAlpha(pressed ? Theme.Accent : Color.FromArgb(44, 48, 60), alpha));
        using var edge = new Pen(WithAlpha(Color.FromArgb(92, 100, 118), alpha), 1.2f);
        g.FillEllipse(fill, rect);
        g.DrawEllipse(edge, rect);
        using var font = new Font(Theme.Small.FontFamily, 6.5f, FontStyle.Bold);
        DrawCenteredText(g, "PS", font, rect, pressed ? Color.White : Color.FromArgb(170, 176, 192), alpha);
    }

    private void DrawPill(Graphics g, PointF c, float w, float h, bool pressed, Color fill, int alpha)
    {
        var rect = new RectangleF(c.X - w / 2, c.Y - h / 2, w, h);
        using var path = Theme.RoundedRect(rect, Math.Min(w, h) / 2);
        using var brush = new SolidBrush(WithAlpha(pressed ? Theme.Accent : fill, alpha));
        using var edge = new Pen(WithAlpha(ButtonEdge, alpha));
        g.FillPath(brush, path);
        g.DrawPath(edge, path);
    }

    private Color SymbolGray() => IsDualSense
        ? (Theme.IsDark ? Color.FromArgb(150, 158, 176) : Color.FromArgb(150, 156, 168))
        : Color.FromArgb(150, 158, 176);

    /// <summary>Texto centralizado com GDI+ (respeita a escala; o TextRenderer ignoraria).</summary>
    private static void DrawCenteredText(Graphics g, string text, Font font, RectangleF rect, Color color, int alpha)
    {
        using var brush = new SolidBrush(WithAlpha(color, alpha));
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(text, font, brush, rect, format);
    }

    private static void FillShape(Graphics g, GraphicsPath path, Color fill, Color edge, int alpha, float outlineWidth = 1.5f)
    {
        if (path.PointCount == 0)
        {
            return;
        }

        using var brush = new SolidBrush(WithAlpha(fill, alpha));
        using var pen = new Pen(WithAlpha(edge, alpha), outlineWidth);
        g.FillPath(brush, path);
        g.DrawPath(pen, path);
    }

    private static void Rotate(PointF[] points, PointF center, int quarter)
    {
        for (int i = 0; i < points.Length; i++)
        {
            float x = points[i].X, y = points[i].Y;
            for (int q = 0; q < quarter; q++)
            {
                (x, y) = (-y, x);
            }

            points[i] = new PointF(center.X + x, center.Y + y);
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
                    // Quadrática vira a cúbica equivalente.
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
