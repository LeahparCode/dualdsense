using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace DualDsense.App.UI;

/// <summary>Tipo de aviso: muda a cor do anel e os detalhes do ícone.</summary>
internal enum ToastKind
{
    Connected,
    Disconnected,
    Charging,
    LowBattery,
}

/// <summary>O que o aviso mostra: título, linha de baixo, número do controle e bateria (-1 = desconhecida).</summary>
internal sealed record ToastContent(ToastKind Kind, string Title, string Subtitle, int PlayerSlot, int BatteryPercent, bool Charging);

/// <summary>
/// Aviso de "Controle conectado" no estilo das conquistas do Xbox 360: o círculo com o ícone
/// aparece primeiro, a pílula se estende revelando o texto, um brilho passa por ela e, depois de
/// alguns segundos, ela se recolhe e some. Fica no centro inferior da tela, por cima de tudo,
/// sem roubar o foco e sem bloquear cliques. Desenhada com transparência por pixel (bordas suaves).
/// </summary>
internal sealed partial class ConnectToast : Form
{
    // Linha do tempo, em milissegundos.
    private const int PopIn = 260;
    private const int Expand = 420;
    private const int Hold = 3600;
    private const int Collapse = 360;
    private const int PopOut = 220;
    private const int Total = PopIn + Expand + Hold + Collapse + PopOut;

    private static readonly Queue<ToastContent> Pending = new();
    private static ConnectToast? _current;

    private readonly string _title;
    private readonly string _subtitle;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly System.Diagnostics.Stopwatch _clock = new();
    private readonly float _scale;
    private readonly int _fullWidth;
    private readonly int _height;
    private readonly Font _titleFont;
    private readonly Font _subtitleFont;

    private readonly ToastContent _content;
    private readonly Color _ring;
    private readonly Color _ringLight;

    private ConnectToast(ToastContent content)
    {
        _content = content;
        _title = content.Title;
        _subtitle = content.Subtitle;
        (_ring, _ringLight) = content.Kind switch
        {
            ToastKind.Disconnected => (Color.FromArgb(112, 120, 138), Color.FromArgb(150, 156, 170)),
            ToastKind.Charging => (Theme.Accent, Theme.AccentHover),
            ToastKind.LowBattery => (Color.FromArgb(232, 150, 40), Color.FromArgb(250, 190, 90)),
            _ => (Color.FromArgb(200, 204, 212), Color.FromArgb(250, 251, 253)),
        };
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;

        using (var screen = Graphics.FromHwnd(IntPtr.Zero))
        {
            _scale = screen.DpiX / 96f;
        }

        _height = (int)(76 * _scale);
        _titleFont = new Font(Theme.Body.FontFamily, 19 * _scale, FontStyle.Regular, GraphicsUnit.Pixel);
        _subtitleFont = new Font(Theme.Body.FontFamily, 19 * _scale, FontStyle.Regular, GraphicsUnit.Pixel);

        // Largura: círculo + texto mais longo + folga.
        int textWidth = Math.Max(TextRenderer.MeasureText(_title, _titleFont).Width, TextRenderer.MeasureText(_subtitle, _subtitleFont).Width);
        _fullWidth = _height + textWidth + (int)(40 * _scale);

        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 720);
        Bounds = new Rectangle(area.Left + (area.Width - _fullWidth) / 2, area.Bottom - _height - (int)(70 * _scale), _fullWidth, _height);

        _timer.Tick += (_, _) => Frame();
    }

    /// <summary>Mostra o aviso (ou põe na fila, se já houver um na tela). Chame na thread da interface.</summary>
    public static void Present(ToastContent content)
    {
        if (_current is not null)
        {
            Pending.Enqueue(content);
            return;
        }

        _current = new ConnectToast(content);
        _current.FormClosed += (_, _) =>
        {
            _current = null;
            if (Pending.Count > 0)
            {
                Present(Pending.Dequeue());
            }
        };
        _current.Show();
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WsExLayered = 0x00080000;
            const int WsExTransparent = 0x00000020;
            const int WsExToolWindow = 0x00000080;
            const int WsExNoActivate = 0x08000000;
            const int WsExTopmost = 0x00000008;
            var cp = base.CreateParams;
            cp.ExStyle |= WsExLayered | WsExTransparent | WsExToolWindow | WsExNoActivate | WsExTopmost;
            return cp;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _clock.Start();
        _timer.Start();
        Frame();
    }

    private void Frame()
    {
        long t = _clock.ElapsedMilliseconds;
        if (t >= Total)
        {
            _timer.Stop();
            Close();
            return;
        }

        using var bitmap = new Bitmap(_fullWidth, _height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);
            Render(g, t);
        }

        PushToScreen(bitmap);
    }

    private void Render(Graphics g, long t)
    {
        float h = _height;
        float pad = 3 * _scale;
        float circle = h - pad * 2;

        // 1) Círculo "estala" (passa de 100% e volta). 5) Sai encolhendo.
        float circleScale;
        float alpha = 1;
        if (t < PopIn)
        {
            float p = t / (float)PopIn;
            circleScale = EaseOutBack(p);
            alpha = Math.Min(1, p * 1.6f);
        }
        else if (t > Total - PopOut)
        {
            float p = (t - (Total - PopOut)) / (float)PopOut;
            circleScale = 1 - EaseInCubic(p) * 0.6f;
            alpha = 1 - p;
        }
        else
        {
            circleScale = 1;
        }

        // 2) Pílula se estende; 4) recolhe.
        float expand;
        long expandStart = PopIn;
        long collapseStart = PopIn + Expand + Hold;
        if (t < expandStart)
        {
            expand = 0;
        }
        else if (t < expandStart + Expand)
        {
            expand = EaseOutCubic((t - expandStart) / (float)Expand);
        }
        else if (t < collapseStart)
        {
            expand = 1;
        }
        else if (t < collapseStart + Collapse)
        {
            expand = 1 - EaseInCubic((t - collapseStart) / (float)Collapse);
        }
        else
        {
            expand = 0;
        }

        float pillWidth = h + (_fullWidth - h) * expand;
        if (expand > 0.01f)
        {
            DrawPill(g, pillWidth, h, pad, alpha);
            DrawText(g, pillWidth, h, expand, alpha);
            DrawShine(g, pillWidth, h, pad, t);
        }

        // Ícone por cima da ponta esquerda da pílula.
        float cx = h / 2;
        float cy = h / 2;
        float r = circle / 2 * circleScale;
        DrawBadge(g, cx, cy, r, t, alpha);
    }

    private void DrawPill(Graphics g, float width, float h, float pad, float alpha)
    {
        var rect = new RectangleF(pad, pad, width - pad * 2, h - pad * 2);
        using var path = Pill(rect);

        // Brilho externo branco suave e corpo escuro com gradiente, como no Xbox 360.
        using (var glow = new Pen(Color.FromArgb((int)(70 * alpha), 255, 255, 255), 4 * _scale))
        {
            g.DrawPath(glow, path);
        }

        using (var body = new LinearGradientBrush(rect, Color.FromArgb((int)(245 * alpha), 74, 76, 80), Color.FromArgb((int)(245 * alpha), 22, 23, 26), LinearGradientMode.Vertical))
        {
            g.FillPath(body, path);
        }

        // Faixa de reflexo na metade de cima.
        var gloss = new RectangleF(rect.X + rect.Height / 2, rect.Y + 2 * _scale, Math.Max(1, rect.Width - rect.Height), rect.Height * 0.42f);
        using (var glossPath = Pill(gloss))
        using (var glossBrush = new LinearGradientBrush(gloss, Color.FromArgb((int)(55 * alpha), 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical))
        {
            g.FillPath(glossBrush, glossPath);
        }

        using var border = new Pen(Color.FromArgb((int)(230 * alpha), 200, 202, 206), 2f * _scale);
        g.DrawPath(border, path);
    }

    private void DrawText(Graphics g, float width, float h, float expand, float alpha)
    {
        // O texto aparece deslizando junto com a pílula e só dentro dela.
        float textX = h + 6 * _scale;
        var clip = new RectangleF(h * 0.5f, 0, Math.Max(0, width - h * 0.5f - 8 * _scale), h);
        var saved = g.Save();
        g.SetClip(clip);

        float textAlpha = alpha * Math.Clamp((expand - 0.25f) / 0.75f, 0, 1);
        float slide = (1 - expand) * 30 * _scale;
        using var titleBrush = new SolidBrush(Color.FromArgb((int)(255 * textAlpha), 236, 238, 242));
        using var subBrush = new SolidBrush(Color.FromArgb((int)(255 * textAlpha), 214, 218, 226));
        g.DrawString(_title, _titleFont, titleBrush, textX - slide, h * 0.13f);
        g.DrawString(_subtitle, _subtitleFont, subBrush, textX - slide, h * 0.50f);
        g.Restore(saved);
    }

    /// <summary>3) Um brilho diagonal atravessa a pílula logo depois de abrir.</summary>
    private void DrawShine(Graphics g, float width, float h, float pad, long t)
    {
        long start = PopIn + Expand - 80;
        const int duration = 650;
        if (t < start || t > start + duration)
        {
            return;
        }

        float p = (t - start) / (float)duration;
        float x = -h + (width + h * 2) * EaseInOutSine(p);
        var rect = new RectangleF(pad, pad, width - pad * 2, h - pad * 2);
        using var clipPath = Pill(rect);
        var saved = g.Save();
        g.SetClip(clipPath);
        var band = new RectangleF(x, 0, h * 0.9f, h);
        using (var brush = new LinearGradientBrush(band, Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal))
        {
            brush.InterpolationColors = new ColorBlend
            {
                Colors = [Color.FromArgb(0, 255, 255, 255), Color.FromArgb(90, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)],
                Positions = [0f, 0.5f, 1f],
            };
            g.TranslateTransform(x + band.Width / 2, h / 2);
            g.RotateTransform(18);
            g.TranslateTransform(-(x + band.Width / 2), -h / 2);
            g.FillRectangle(brush, band.X, -h, band.Width, h * 3);
        }

        g.Restore(saved);
    }

    /// <summary>
    /// Ícone redondo: disco escuro com anel claro (girando na entrada), o número do controle em cima,
    /// o controle em silhueta no meio e a bateria embaixo.
    /// </summary>
    private void DrawBadge(Graphics g, float cx, float cy, float r, long t, float alpha)
    {
        // No começo da animação de entrada o disco ainda é minúsculo: o GDI+ recusa arcos sem tamanho.
        if (r < 6)
        {
            return;
        }

        var outer = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        int a = (int)(255 * alpha);

        using (var disc = new PathGradientBrush(EllipsePath(outer)))
        {
            disc.CenterColor = Color.FromArgb(a, 52, 54, 60);
            disc.SurroundColors = [Color.FromArgb(a, 20, 21, 24)];
            g.FillEllipse(disc, outer);
        }

        // Anel: inteiro e claro como no print, com um trecho brilhante que dá uma volta na entrada.
        float ringWidth = Math.Max(2f, r * 0.075f);
        var ring = RectangleF.Inflate(outer, -ringWidth * 1.6f, -ringWidth * 1.6f);
        using (var glow = new Pen(Color.FromArgb((int)(70 * alpha), _ring), ringWidth * 3))
        using (var ringPen = new Pen(Color.FromArgb(a, _ring), ringWidth))
        {
            g.DrawEllipse(glow, ring);
            g.DrawEllipse(ringPen, ring);
        }

        float entry = Math.Min(1, t / (float)(PopIn + Expand));
        if (entry is > 0 and < 1 && ring.Width > 2)
        {
            float sweep = (_content.Kind == ToastKind.Disconnected ? -360 : 360) * EaseOutCubic(entry);
            using var spark = new Pen(Color.FromArgb((int)(a * (1 - entry)), _ringLight), ringWidth * 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawArc(spark, ring, -90 + sweep, 70);
        }

        var glyph = _content.Kind == ToastKind.Disconnected ? Color.FromArgb(a, 170, 176, 190) : Color.FromArgb(a, 246, 247, 250);

        // Número do controle, em cima.
        if (_content.PlayerSlot > 0)
        {
            using var numberFont = new Font(Theme.Body.FontFamily, r * 0.36f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(glyph);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString(_content.PlayerSlot.ToString(System.Globalization.CultureInfo.InvariantCulture), numberFont, brush,
                new RectangleF(cx - r, cy - r * 0.78f, r * 2, r * 0.5f), format);
        }

        // Controle em silhueta, no meio.
        float size = r * 0.92f;
        using (var pad = ControllerSilhouette(cx, cy - r * 0.02f, size))
        using (var fill = new SolidBrush(glyph))
        {
            g.FillPath(fill, pad);
        }

        using (var cut = new SolidBrush(Color.FromArgb(a, 30, 31, 36)))
        {
            float u = size / 10f;
            float y = cy - r * 0.02f;
            g.FillRectangle(cut, cx - u * 3.15f, y - u * 0.55f, u * 1.5f, u * 0.5f);
            g.FillRectangle(cut, cx - u * 2.65f, y - u * 1.05f, u * 0.5f, u * 1.5f);
            foreach (var (dx, dy) in new[] { (2.4f, -1.05f), (3.0f, -0.45f), (2.4f, 0.15f), (1.8f, -0.45f) })
            {
                g.FillEllipse(cut, cx + u * dx - u * 0.26f, y + u * dy - u * 0.26f, u * 0.52f, u * 0.52f);
            }
        }

        DrawBattery(g, cx, cy + r * 0.56f, r, alpha, glyph);
    }

    /// <summary>Bateria pequena embaixo do controle: nível colorido, raio carregando, "?" se desconhecida.</summary>
    private void DrawBattery(Graphics g, float cx, float cy, float r, float alpha, Color outline)
    {
        int a = (int)(255 * alpha);
        float w = r * 0.62f, h = r * 0.30f;
        var body = new RectangleF(cx - w / 2 - r * 0.03f, cy - h / 2, w, h);
        var tip = new RectangleF(body.Right + 1, cy - h * 0.2f, Math.Max(1.5f, r * 0.05f), h * 0.4f);

        using (var pen = new Pen(outline, Math.Max(1.2f, r * 0.045f)))
        using (var path = Theme.RoundedRect(body, h * 0.25f))
        using (var tipBrush = new SolidBrush(outline))
        {
            g.DrawPath(pen, path);
            g.FillRectangle(tipBrush, tip);
        }

        int percent = _content.BatteryPercent;
        var inner = RectangleF.Inflate(body, -r * 0.055f, -r * 0.055f);
        if (percent < 0)
        {
            using var font = new Font(Theme.Body.FontFamily, h * 0.78f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var brush = new SolidBrush(outline);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("?", font, brush, body, format);
            return;
        }

        Color level = _content.Kind == ToastKind.Disconnected
            ? Color.FromArgb(a, 150, 156, 170)
            : percent <= 10 ? Color.FromArgb(a, Theme.Bad) : percent <= 30 ? Color.FromArgb(a, Theme.Warn) : Color.FromArgb(a, 70, 214, 140);
        float fraction = Math.Clamp(percent / 100f, 0.06f, 1f);
        using (var fill = new SolidBrush(level))
        {
            g.FillRectangle(fill, inner.X, inner.Y, inner.Width * fraction, inner.Height);
        }

        if (_content.Charging)
        {
            float s = h / 10f;
            PointF[] bolt =
            [
                new(cx + 1 * s, cy - 4.5f * s), new(cx - 2.5f * s, cy + 0.5f * s), new(cx - 0.2f * s, cy + 0.5f * s),
                new(cx - 1 * s, cy + 4.5f * s), new(cx + 2.5f * s, cy - 0.5f * s), new(cx + 0.2f * s, cy - 0.5f * s),
            ];
            using var boltBrush = new SolidBrush(Color.FromArgb(a, 255, 255, 255));
            using var boltEdge = new Pen(Color.FromArgb(a, 20, 21, 24), Math.Max(0.8f, s * 0.6f));
            g.DrawPolygon(boltEdge, bolt);
            g.FillPolygon(boltBrush, bolt);
        }
    }

    /// <summary>Silhueta de controle genérico: corpo arredondado com duas empunhaduras.</summary>
    private static GraphicsPath ControllerSilhouette(float cx, float cy, float size)
    {
        float u = size / 10f;
        var path = new GraphicsPath();
        path.StartFigure();
        path.AddBezier(cx - u * 2.2f, cy - u * 2.1f, cx - u * 0.9f, cy - u * 1.7f, cx + u * 0.9f, cy - u * 1.7f, cx + u * 2.2f, cy - u * 2.1f);
        path.AddBezier(cx + u * 2.2f, cy - u * 2.1f, cx + u * 4.0f, cy - u * 2.6f, cx + u * 5.0f, cy - u * 0.6f, cx + u * 4.9f, cy + u * 1.6f);
        path.AddBezier(cx + u * 4.9f, cy + u * 1.6f, cx + u * 4.85f, cy + u * 3.4f, cx + u * 3.4f, cy + u * 3.4f, cx + u * 2.6f, cy + u * 2.1f);
        path.AddBezier(cx + u * 2.6f, cy + u * 2.1f, cx + u * 2.1f, cy + u * 1.3f, cx + u * 1.4f, cy + u * 1.2f, cx, cy + u * 1.2f);
        path.AddBezier(cx, cy + u * 1.2f, cx - u * 1.4f, cy + u * 1.2f, cx - u * 2.1f, cy + u * 1.3f, cx - u * 2.6f, cy + u * 2.1f);
        path.AddBezier(cx - u * 2.6f, cy + u * 2.1f, cx - u * 3.4f, cy + u * 3.4f, cx - u * 4.85f, cy + u * 3.4f, cx - u * 4.9f, cy + u * 1.6f);
        path.AddBezier(cx - u * 4.9f, cy + u * 1.6f, cx - u * 5.0f, cy - u * 0.6f, cx - u * 4.0f, cy - u * 2.6f, cx - u * 2.2f, cy - u * 2.1f);
        path.CloseFigure();
        return path;
    }

    private static GraphicsPath Pill(RectangleF rect)
    {
        var path = new GraphicsPath();
        float d = Math.Min(rect.Height, rect.Width);
        path.AddArc(rect.X, rect.Y, d, d, 90, 180);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 180);
        path.CloseFigure();
        return path;
    }

    private static GraphicsPath EllipsePath(RectangleF rect)
    {
        var path = new GraphicsPath();
        path.AddEllipse(rect);
        return path;
    }

    private static float EaseOutBack(float p)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1;
        return 1 + c3 * MathF.Pow(p - 1, 3) + c1 * MathF.Pow(p - 1, 2);
    }

    private static float EaseOutCubic(float p) => 1 - MathF.Pow(1 - p, 3);

    private static float EaseInCubic(float p) => p * p * p;

    private static float EaseInOutSine(float p) => -(MathF.Cos(MathF.PI * p) - 1) / 2;

    // ----- Janela com transparência por pixel -----

    private void PushToScreen(Bitmap bitmap)
    {
        IntPtr screenDc = GetDC(IntPtr.Zero);
        IntPtr memDc = CreateCompatibleDC(screenDc);
        IntPtr hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
        IntPtr old = SelectObject(memDc, hBitmap);
        try
        {
            var size = new NativeSize(bitmap.Width, bitmap.Height);
            var source = new NativePoint(0, 0);
            var top = new NativePoint(Left, Top);
            var blend = new BlendFunction { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screenDc, ref top, ref size, memDc, ref source, 0, ref blend, 2);
        }
        finally
        {
            SelectObject(memDc, old);
            DeleteObject(hBitmap);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _titleFont.Dispose();
            _subtitleFont.Dispose();
        }

        base.Dispose(disposing);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint(int x, int y)
    {
        public int X = x;
        public int Y = y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize(int cx, int cy)
    {
        public int Cx = cx;
        public int Cy = cy;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref NativePoint pptDst, ref NativeSize psize,
        IntPtr hdcSrc, ref NativePoint pprSrc, int crKey, ref BlendFunction pblend, int dwFlags);

    [LibraryImport("user32.dll")]
    private static partial IntPtr GetDC(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(IntPtr hWnd, IntPtr hDc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr CreateCompatibleDC(IntPtr hDc);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(IntPtr hDc);

    [LibraryImport("gdi32.dll")]
    private static partial IntPtr SelectObject(IntPtr hDc, IntPtr hObject);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(IntPtr hObject);
}
