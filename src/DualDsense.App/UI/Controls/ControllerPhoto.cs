using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using DualDsense.Core.Graphics;
using DualDsense.Core.Protocol;

namespace DualDsense.App.UI.Controls;

public enum ControllerModel
{
    DualSense,
    DualShock4,
}

internal enum SpotKind
{
    Rect,
    Circle,
    Path,
    Line,
    Point,
}

/// <summary>Uma área de botão numa foto, em pixels da imagem (ver tools/controller_photos.py).</summary>
internal readonly record struct PhotoSpot(SpotKind Kind, float X, float Y, float W, float H, string? Path);

/// <summary>
/// Teste ao vivo sobre fotos do controle: de frente (botões, analógicos, touchpad, barra de luz)
/// e de cima (L1, L2, R1, R2). Cada botão apertado acende por cima da foto. As fotos já
/// redimensionadas ficam em cache, então redesenhar a 30 quadros por segundo é barato.
/// </summary>
internal sealed class ControllerPhoto : Control
{
    private const float TopViewWidthRatio = 0.62f;
    private const int Gap = 6;

    private static readonly Dictionary<string, GraphicsPath> PathCache = [];

    private readonly Dictionary<string, Image> _photos = [];
    private Bitmap? _frontScaled;
    private Bitmap? _topScaled;

    // Máscaras da barra de luz (brilho e faixa), já no tamanho de tela, pintadas com a cor atual.
    private Bitmap? _frontLight, _frontGlow, _topLight, _topGlow;
    private string _cacheKey = string.Empty;

    private ControllerState _state = ControllerState.Neutral;
    private bool _connected;
    private Color _light = Color.FromArgb(47, 107, 255);
    private byte _playerLeds = PlayerLedPatterns.Player1;
    private ControllerModel _model = ControllerModel.DualSense;

    public ControllerPhoto()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Size = new Size(584, 520);
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Foto do controle com os botões acendendo ao vivo";
    }

    public ControllerModel Model
    {
        get => _model;
        set
        {
            if (_model != value)
            {
                _model = value;
                Invalidate();
            }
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

    private string Prefix => _model == ControllerModel.DualSense ? "DualSense" : "DualShock4";

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        var front = Photo(Prefix + "Front");
        var top = Photo(Prefix + "Top");
        if (front is null || top is null)
        {
            return;
        }

        // Frente ocupa a largura; a vista de cima fica embaixo, menor.
        int textHeight = 22;
        float frontScale = Math.Min((float)Width / front.Width, (Height - textHeight - Gap) * 0.68f / front.Height);
        var frontRect = new RectangleF((Width - front.Width * frontScale) / 2, 0, front.Width * frontScale, front.Height * frontScale);
        float topScale = Math.Min(Width * TopViewWidthRatio / top.Width, (Height - textHeight - Gap - frontRect.Height) / top.Height);
        var topRect = new RectangleF((Width - top.Width * topScale) / 2, frontRect.Bottom + Gap, top.Width * topScale, top.Height * topScale);

        EnsureScaled(front, top, frontRect, topRect);

        if (!Theme.IsDark)
        {
            // No tema claro, uma sombra suave separa o controle branco do fundo branco.
            DrawSoftShadow(g, frontRect);
            DrawSoftShadow(g, topRect);
        }

        g.DrawImageUnscaled(_frontScaled!, (int)frontRect.X, (int)frontRect.Y);
        g.DrawImageUnscaled(_topScaled!, (int)topRect.X, (int)topRect.Y);

        if (_connected)
        {
            // A barra de luz da foto ganha a cor real, seguindo exatamente as faixas da imagem.
            bool off = _light.R + _light.G + _light.B < 24;
            var color = off ? Color.FromArgb(60, 64, 76) : _light;
            Tint(g, _frontGlow, frontRect.Location, color, off ? 0 : 0.85f);
            Tint(g, _frontLight, frontRect.Location, color, 1);
            Tint(g, _topGlow, topRect.Location, color, off ? 0 : 0.85f);
            Tint(g, _topLight, topRect.Location, color, 1);
        }

        var s = _connected ? _state : ControllerState.Neutral;
        DrawFrontOverlays(g, frontRect, frontScale, s);
        DrawTopOverlays(g, topRect, topScale, s);

        string caption = _connected
            ? $"L2 {s.L2}   ·   R2 {s.R2}"
            : "Conecte um DualSense ou DualShock 4 por cabo USB ou Bluetooth para testar.";
        TextRenderer.DrawText(g, caption, Theme.Small, new Rectangle(0, (int)topRect.Bottom + 2, Width, textHeight),
            Theme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private void DrawFrontOverlays(Graphics g, RectangleF area, float scale, in ControllerState s)
    {
        var spots = ControllerPhotoSpots.Images[Prefix + "Front"];
        var saved = g.Save();
        g.TranslateTransform(area.X, area.Y);
        g.ScaleTransform(scale, scale);
        float px = 1 / scale; // 1 pixel de tela em coordenadas da foto

        if (_connected)
        {
            DrawPlayerLeds(g, spots, px);
        }

        Highlight(g, spots, "Up", s.DPad is DPad.Up or DPad.UpLeft or DPad.UpRight, px);
        Highlight(g, spots, "Down", s.DPad is DPad.Down or DPad.DownLeft or DPad.DownRight, px);
        Highlight(g, spots, "Left", s.DPad is DPad.Left or DPad.UpLeft or DPad.DownLeft, px);
        Highlight(g, spots, "Right", s.DPad is DPad.Right or DPad.UpRight or DPad.DownRight, px);
        Highlight(g, spots, "Triangle", s.IsPressed(Buttons.Triangle), px);
        Highlight(g, spots, "Circle", s.IsPressed(Buttons.Circle), px);
        Highlight(g, spots, "Cross", s.IsPressed(Buttons.Cross), px);
        Highlight(g, spots, "Square", s.IsPressed(Buttons.Square), px);
        Highlight(g, spots, "Create", s.IsPressed(Buttons.Create), px);
        Highlight(g, spots, "Options", s.IsPressed(Buttons.Options), px);
        Highlight(g, spots, "PS", s.IsPressed(Buttons.PS), px);
        Highlight(g, spots, "Mute", s.IsPressed(Buttons.Mute), px);
        Highlight(g, spots, "Touchpad", s.IsPressed(Buttons.Touchpad), px, fillAlpha: 70);

        if (spots.TryGetValue("Touchpad", out var pad))
        {
            DrawTouches(g, Shape(pad).GetBounds(), s, px);
        }

        if (_connected)
        {
            DrawStick(g, spots, "LStick", s.LeftX, s.LeftY, s.IsPressed(Buttons.L3), px);
            DrawStick(g, spots, "RStick", s.RightX, s.RightY, s.IsPressed(Buttons.R3), px);
        }

        g.Restore(saved);
    }

    private void DrawTopOverlays(Graphics g, RectangleF area, float scale, in ControllerState s)
    {
        var spots = ControllerPhotoSpots.Images[Prefix + "Top"];
        var saved = g.Save();
        g.TranslateTransform(area.X, area.Y);
        g.ScaleTransform(scale, scale);
        float px = 1 / scale;

        Highlight(g, spots, "L1", s.IsPressed(Buttons.L1), px);
        Highlight(g, spots, "R1", s.IsPressed(Buttons.R1), px);
        DrawAnalogTrigger(g, spots, "L2", s.L2, px);
        DrawAnalogTrigger(g, spots, "R2", s.R2, px);
        g.Restore(saved);
    }

    /// <summary>Destaque de botão apertado: preenchimento translúcido, brilho em volta e contorno.</summary>
    private static void Highlight(Graphics g, IReadOnlyDictionary<string, PhotoSpot> spots, string name, bool pressed, float px, int fillAlpha = 150)
    {
        if (!pressed || !spots.TryGetValue(name, out var spot))
        {
            return;
        }

        var path = Shape(spot);
        using (var glow = new Pen(Color.FromArgb(70, Theme.Accent), 8 * px) { LineJoin = LineJoin.Round })
        {
            g.DrawPath(glow, path);
        }

        using var fill = new SolidBrush(Color.FromArgb(fillAlpha, Theme.Accent));
        using var ring = new Pen(Theme.AccentHover, 2 * px) { LineJoin = LineJoin.Round };
        g.FillPath(fill, path);
        g.DrawPath(ring, path);
    }

    /// <summary>Gatilho analógico: enche de cima para baixo conforme a pressão.</summary>
    private static void DrawAnalogTrigger(Graphics g, IReadOnlyDictionary<string, PhotoSpot> spots, string name, byte value, float px)
    {
        if (value == 0 || !spots.TryGetValue(name, out var spot))
        {
            return;
        }

        var path = Shape(spot);
        var bounds = path.GetBounds();
        var saved = g.Save();
        g.SetClip(path, CombineMode.Intersect);
        using (var fill = new SolidBrush(Color.FromArgb(160, Theme.Accent)))
        {
            g.FillRectangle(fill, bounds.X, bounds.Y, bounds.Width, bounds.Height * value / 255f);
        }

        g.Restore(saved);
        using var ring = new Pen(Theme.AccentHover, 2 * px) { LineJoin = LineJoin.Round };
        g.DrawPath(ring, path);
    }

    /// <summary>Desenha uma máscara branca (já no tamanho de tela) trocando o branco pela cor dada.</summary>
    private static void Tint(Graphics g, Bitmap? mask, PointF at, Color color, float opacity)
    {
        if (mask is null || opacity <= 0)
        {
            return;
        }

        var matrix = new ColorMatrix(
        [
            [0, 0, 0, 0, 0],
            [0, 0, 0, 0, 0],
            [0, 0, 0, 0, 0],
            [0, 0, 0, opacity, 0],
            [color.R / 255f, color.G / 255f, color.B / 255f, 0, 1],
        ]);
        using var attributes = new ImageAttributes();
        attributes.SetColorMatrix(matrix);
        g.DrawImage(mask, new Rectangle((int)at.X, (int)at.Y, mask.Width, mask.Height), 0, 0, mask.Width, mask.Height, GraphicsUnit.Pixel, attributes);
    }

    private void DrawPlayerLeds(Graphics g, IReadOnlyDictionary<string, PhotoSpot> spots, float px)
    {
        if (!spots.TryGetValue("Leds", out var leds))
        {
            return;
        }

        for (int i = 0; i < 5; i++)
        {
            if ((_playerLeds & (1 << i)) == 0)
            {
                continue;
            }

            float x = leds.X + (i - 2) * 8;
            using var glow = new SolidBrush(Color.FromArgb(90, Color.White));
            using var dot = new SolidBrush(Color.White);
            g.FillEllipse(glow, x - 4 * px - 1.5f, leds.Y - 4 * px - 1.5f, 8 * px + 3, 8 * px + 3);
            g.FillEllipse(dot, x - 1.6f, leds.Y - 1.6f, 3.2f, 3.2f);
        }
    }

    private static void DrawTouches(Graphics g, RectangleF pad, in ControllerState s, float px)
    {
        foreach (var t in new[] { s.Touch1, s.Touch2 })
        {
            if (!t.Active)
            {
                continue;
            }

            float x = pad.X + pad.Width * t.X / TouchPoint.MaxX;
            float y = pad.Y + pad.Height * t.Y / TouchPoint.MaxY;
            float r = 9 * px;
            using var fill = new SolidBrush(Color.FromArgb(200, Theme.Accent));
            using var ring = new Pen(Color.White, 2 * px);
            g.FillEllipse(fill, x - r, y - r, r * 2, r * 2);
            g.DrawEllipse(ring, x - r, y - r, r * 2, r * 2);
        }
    }

    /// <summary>Analógico: um anel acompanha a posição; apertado (L3/R3), enche.</summary>
    private static void DrawStick(Graphics g, IReadOnlyDictionary<string, PhotoSpot> spots, string name, byte x, byte y, bool pressed, float px)
    {
        if (!spots.TryGetValue(name, out var spot))
        {
            return;
        }

        float travel = spot.W * 0.45f;
        float dx = (x - 127.5f) / 127.5f * travel;
        float dy = (y - 127.5f) / 127.5f * travel;
        float r = spot.W * 0.5f;
        var rect = new RectangleF(spot.X + dx - r, spot.Y + dy - r, r * 2, r * 2);
        bool moved = Math.Abs(dx) > travel * 0.08f || Math.Abs(dy) > travel * 0.08f;

        if (pressed)
        {
            using var fill = new SolidBrush(Color.FromArgb(150, Theme.Accent));
            g.FillEllipse(fill, rect);
        }

        using var ring = new Pen(Color.FromArgb(moved || pressed ? 255 : 120, Theme.AccentHover), 2.5f * px);
        g.DrawEllipse(ring, rect);
        using var dot = new SolidBrush(Theme.AccentHover);
        g.FillEllipse(dot, spot.X + dx - 3 * px, spot.Y + dy - 3 * px, 6 * px, 6 * px);
    }

    private static void DrawSoftShadow(Graphics g, RectangleF rect)
    {
        var ellipse = new RectangleF(rect.X + rect.Width * 0.08f, rect.Bottom - rect.Height * 0.10f, rect.Width * 0.84f, rect.Height * 0.16f);
        using var path = new GraphicsPath();
        path.AddEllipse(ellipse);
        using var brush = new PathGradientBrush(path)
        {
            CenterColor = Color.FromArgb(40, 0, 0, 0),
            SurroundColors = [Color.FromArgb(0, 0, 0, 0)],
        };
        g.FillEllipse(brush, ellipse);
    }

    /// <summary>Redimensiona as fotos uma vez por tamanho/modelo/estado (esmaecida sem controle).</summary>
    private void EnsureScaled(Image front, Image top, RectangleF frontRect, RectangleF topRect)
    {
        string key = $"{_model}|{(int)frontRect.Width}x{(int)frontRect.Height}|{(int)topRect.Width}x{(int)topRect.Height}|{_connected}";
        if (key == _cacheKey && _frontScaled is not null && _topScaled is not null)
        {
            return;
        }

        _cacheKey = key;
        DisposeScaled();
        float opacity = _connected ? 1f : 0.55f;
        var frontSize = Size.Round(frontRect.Size);
        var topSize = Size.Round(topRect.Size);
        _frontScaled = Scale(front, frontSize, opacity);
        _topScaled = Scale(top, topSize, opacity);
        _frontLight = ScaleOptional(Prefix + "FrontLight", frontSize);
        _frontGlow = ScaleOptional(Prefix + "FrontGlow", frontSize);
        _topLight = ScaleOptional(Prefix + "TopLight", topSize);
        _topGlow = ScaleOptional(Prefix + "TopGlow", topSize);
    }

    private Bitmap? ScaleOptional(string name, Size size) => Photo(name) is { } image ? Scale(image, size, 1f) : null;

    private void DisposeScaled()
    {
        foreach (var bitmap in new[] { _frontScaled, _topScaled, _frontLight, _frontGlow, _topLight, _topGlow })
        {
            bitmap?.Dispose();
        }

        _frontScaled = _topScaled = _frontLight = _frontGlow = _topLight = _topGlow = null;
    }

    private static Bitmap Scale(Image source, Size size, float opacity)
    {
        var bitmap = new Bitmap(Math.Max(1, size.Width), Math.Max(1, size.Height), PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bitmap);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        using var attributes = new ImageAttributes();
        attributes.SetWrapMode(WrapMode.TileFlipXY);
        if (opacity < 1)
        {
            attributes.SetColorMatrix(new ColorMatrix { Matrix33 = opacity });
        }

        g.DrawImage(source, new Rectangle(Point.Empty, bitmap.Size), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
        return bitmap;
    }

    private Image? Photo(string name)
    {
        if (_photos.TryGetValue(name, out var image))
        {
            return image;
        }

        using var stream = typeof(ControllerPhoto).Assembly.GetManifestResourceStream($"Controllers.{name}.png");
        if (stream is null)
        {
            return null;
        }

        // Copia para um Bitmap próprio: Image.FromStream exige o stream aberto enquanto a imagem existir.
        using var loaded = Image.FromStream(stream);
        image = new Bitmap(loaded);
        _photos[name] = image;
        return image;
    }

    private static GraphicsPath Shape(PhotoSpot spot)
    {
        string key = $"{spot.Kind}|{spot.X}|{spot.Y}|{spot.W}|{spot.H}|{spot.Path}";
        if (PathCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var path = spot.Kind switch
        {
            SpotKind.Circle => Ellipse(spot),
            SpotKind.Rect => Theme.RoundedRect(new RectangleF(spot.X - spot.W / 2, spot.Y - spot.H / 2, spot.W, spot.H), Math.Min(spot.W, spot.H) * 0.28f),
            _ => ToGraphicsPath(spot.Path ?? string.Empty),
        };
        PathCache[key] = path;
        return path;
    }

    private static GraphicsPath Ellipse(PhotoSpot spot)
    {
        var path = new GraphicsPath();
        path.AddEllipse(spot.X - spot.W, spot.Y - spot.W, spot.W * 2, spot.W * 2);
        return path;
    }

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
                    var q = new PointF(c.X1, c.Y1);
                    var end = new PointF(c.X, c.Y);
                    path.AddBezier(current,
                        new PointF(current.X + 2f / 3 * (q.X - current.X), current.Y + 2f / 3 * (q.Y - current.Y)),
                        new PointF(end.X + 2f / 3 * (q.X - end.X), end.Y + 2f / 3 * (q.Y - end.Y)),
                        end);
                    current = end;
                    break;
                case PathCommandKind.Close:
                    path.CloseFigure();
                    break;
            }
        }

        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DisposeScaled();
            foreach (var image in _photos.Values)
            {
                image.Dispose();
            }

            _photos.Clear();
        }

        base.Dispose(disposing);
    }
}
