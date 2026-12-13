using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DualDsense.App.UI;

/// <summary>Cores, fontes e utilitários de desenho do DualDsense (tema escuro único).</summary>
internal static partial class Theme
{
    private sealed record Palette(
        bool IsDark, Color Background, Color Sidebar, Color Surface, Color SurfaceHover, Color Border,
        Color Text, Color SubText, Color Accent, Color AccentHover, Color Good, Color Warn, Color Bad,
        Color ControllerBody, Color ControllerPlate);

    private static readonly Palette DarkPalette = new(
        IsDark: true,
        Background: Color.FromArgb(14, 16, 21),
        Sidebar: Color.FromArgb(19, 22, 29),
        Surface: Color.FromArgb(25, 29, 38),
        SurfaceHover: Color.FromArgb(33, 38, 50),
        Border: Color.FromArgb(42, 48, 62),
        Text: Color.FromArgb(234, 238, 247),
        SubText: Color.FromArgb(150, 158, 178),
        Accent: Color.FromArgb(47, 107, 255),
        AccentHover: Color.FromArgb(78, 130, 255),
        Good: Color.FromArgb(61, 214, 140),
        Warn: Color.FromArgb(245, 185, 66),
        Bad: Color.FromArgb(255, 92, 92),
        ControllerBody: Color.FromArgb(44, 50, 64),
        ControllerPlate: Color.FromArgb(22, 25, 33));

    private static readonly Palette LightPalette = new(
        IsDark: false,
        Background: Color.FromArgb(244, 246, 250),
        Sidebar: Color.FromArgb(234, 237, 243),
        Surface: Color.FromArgb(255, 255, 255),
        SurfaceHover: Color.FromArgb(238, 241, 247),
        Border: Color.FromArgb(214, 219, 229),
        Text: Color.FromArgb(20, 24, 33),
        SubText: Color.FromArgb(92, 100, 117),
        Accent: Color.FromArgb(47, 107, 255),
        AccentHover: Color.FromArgb(28, 86, 230),
        Good: Color.FromArgb(22, 150, 88),
        Warn: Color.FromArgb(183, 121, 31),
        Bad: Color.FromArgb(214, 54, 54),
        ControllerBody: Color.FromArgb(250, 251, 253),
        ControllerPlate: Color.FromArgb(34, 38, 48));

    private static Palette _palette = DarkPalette;

    /// <summary>Troca as cores. Janelas já abertas precisam ser recriadas para usar as novas.</summary>
    public static void Apply(DualDsense.Core.Settings.AppTheme theme) =>
        _palette = theme == DualDsense.Core.Settings.AppTheme.Light ? LightPalette : DarkPalette;

    public static bool IsDark => _palette.IsDark;
    public static Color Background => _palette.Background;
    public static Color Sidebar => _palette.Sidebar;
    public static Color Surface => _palette.Surface;
    public static Color SurfaceHover => _palette.SurfaceHover;
    public static Color Border => _palette.Border;
    public static Color Text => _palette.Text;
    public static Color SubText => _palette.SubText;
    public static Color Accent => _palette.Accent;
    public static Color AccentHover => _palette.AccentHover;
    public static Color Good => _palette.Good;
    public static Color Warn => _palette.Warn;
    public static Color Bad => _palette.Bad;
    public static Color ControllerBody => _palette.ControllerBody;
    public static Color ControllerPlate => _palette.ControllerPlate;

    /// <summary>Texto sobre fundo de destaque (botão principal).</summary>
    public static Color OnAccent => Color.White;

    private static readonly string FontFamilyName = PickFont("Segoe UI Variable Text", "Segoe UI");
    private static readonly string DisplayFamilyName = PickFont("Segoe UI Variable Display", "Segoe UI");

    public static readonly Font Body = new(FontFamilyName, 9.75f);
    public static readonly Font BodyBold = new(FontFamilyName, 9.75f, FontStyle.Bold);
    public static readonly Font Small = new(FontFamilyName, 8.75f);
    public static readonly Font Title = new(DisplayFamilyName, 18f, FontStyle.Bold);
    public static readonly Font Heading = new(DisplayFamilyName, 11.5f, FontStyle.Bold);
    public static readonly Font Brand = new(DisplayFamilyName, 15f, FontStyle.Bold);
    public static readonly Font Mono = new(PickFont("Cascadia Mono", "Consolas"), 9f);

    public static Label Label(string text, Font? font = null, Color? color = null) => new()
    {
        Text = text,
        Font = font ?? Body,
        ForeColor = color ?? Text,
        AutoSize = true,
        BackColor = Color.Transparent,
        UseMnemonic = false,
        Margin = new Padding(0, 2, 0, 2),
    };

    public static Label Paragraph(string text, int width, Color? color = null) => new()
    {
        Text = text,
        Font = Small,
        ForeColor = color ?? SubText,
        AutoSize = true,
        MaximumSize = new Size(width, 0),
        BackColor = Color.Transparent,
        UseMnemonic = false,
        Margin = new Padding(0, 0, 0, 6),
    };

    public static Button Button(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            Font = Body,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Surface,
            ForeColor = primary ? OnAccent : Text,
            Cursor = Cursors.Hand,
            Padding = new Padding(10, 4, 10, 4),
            Margin = new Padding(0, 4, 8, 4),
            UseVisualStyleBackColor = false,
        };
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.FlatAppearance.MouseOverBackColor = primary ? AccentHover : SurfaceHover;
        button.FlatAppearance.MouseDownBackColor = primary ? Accent : Border;
        return button;
    }

    public static CheckBox CheckBox(string text) => new()
    {
        Text = text,
        Font = Body,
        ForeColor = Text,
        AutoSize = true,
        FlatStyle = FlatStyle.Standard,
        BackColor = Color.Transparent,
        Margin = new Padding(0, 4, 0, 4),
        Cursor = Cursors.Hand,
    };

    public static RadioButton Radio(string text) => new()
    {
        Text = text,
        Font = Body,
        ForeColor = Text,
        AutoSize = true,
        FlatStyle = FlatStyle.Standard,
        BackColor = Color.Transparent,
        Margin = new Padding(0, 4, 0, 0),
        Cursor = Cursors.Hand,
    };

    public static ComboBox Combo(int width = 220) => new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList,
        FlatStyle = FlatStyle.Flat,
        BackColor = Surface,
        ForeColor = Text,
        Font = Body,
        Width = width,
        Margin = new Padding(0, 4, 8, 4),
    };

    public static NumericUpDown Number(int min, int max, int width = 90) => new()
    {
        Minimum = min,
        Maximum = max,
        BackColor = Surface,
        ForeColor = Text,
        BorderStyle = BorderStyle.FixedSingle,
        Font = Body,
        Width = width,
        Margin = new Padding(0, 4, 8, 4),
    };

    public static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        if (d <= 0.5f)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Color BatteryColor(int percent) => percent switch
    {
        < 0 => SubText,
        <= 15 => Bad,
        <= 35 => Warn,
        _ => Good,
    };

    /// <summary>Barra de título no tema atual (escura ou clara) no Windows 10 (20H1+) e 11.</summary>
    public static void UseDarkTitleBar(IntPtr handle)
    {
        int enabled = IsDark ? 1 : 0;
        _ = DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int));
    }

    private static string PickFont(params string[] names)
    {
        using var installed = new System.Drawing.Text.InstalledFontCollection();
        foreach (string name in names)
        {
            if (installed.Families.Any(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return name;
            }
        }

        return SystemFonts.MessageBoxFont?.FontFamily.Name ?? "Segoe UI";
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
