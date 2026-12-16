using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DualDsense.App.UI;

/// <summary>Cores, fontes e utilitários de desenho do DualDsense (temas escuro e claro).</summary>
internal static partial class Theme
{
    private sealed record Palette(
        bool IsDark, Color Background, Color Sidebar, Color Surface, Color SurfaceHover, Color Border,
        Color Raised, Color Text, Color SubText, Color Accent, Color AccentHover, Color Accent2, Color Good, Color Warn, Color Bad,
        Color ControllerBody, Color ControllerPlate);

    private static readonly Palette DarkPalette = new(
        IsDark: true,
        Background: Color.FromArgb(11, 12, 17),
        Sidebar: Color.FromArgb(16, 18, 25),
        Surface: Color.FromArgb(21, 24, 33),
        SurfaceHover: Color.FromArgb(29, 33, 45),
        Border: Color.FromArgb(39, 44, 59),
        Raised: Color.FromArgb(38, 43, 58),
        Text: Color.FromArgb(237, 240, 248),
        SubText: Color.FromArgb(146, 153, 174),
        Accent: Color.FromArgb(76, 122, 255),
        AccentHover: Color.FromArgb(104, 145, 255),
        Accent2: Color.FromArgb(160, 110, 255),
        Good: Color.FromArgb(61, 214, 140),
        Warn: Color.FromArgb(245, 185, 66),
        Bad: Color.FromArgb(255, 92, 92),
        ControllerBody: Color.FromArgb(62, 70, 88),
        ControllerPlate: Color.FromArgb(20, 23, 30));

    private static readonly Palette LightPalette = new(
        IsDark: false,
        Background: Color.FromArgb(243, 244, 249),
        Sidebar: Color.FromArgb(252, 252, 254),
        Surface: Color.FromArgb(255, 255, 255),
        SurfaceHover: Color.FromArgb(242, 244, 249),
        Border: Color.FromArgb(222, 226, 236),
        Raised: Color.FromArgb(232, 236, 245),
        Text: Color.FromArgb(19, 22, 31),
        SubText: Color.FromArgb(96, 103, 121),
        Accent: Color.FromArgb(62, 104, 245),
        AccentHover: Color.FromArgb(40, 84, 230),
        Accent2: Color.FromArgb(132, 84, 240),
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
    public static Color Raised => _palette.Raised;
    public static Color Accent2 => _palette.Accent2;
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

    /// <summary>Degradê de destaque (azul → violeta). <paramref name="lighten"/> clareia (+) ou escurece (−).</summary>
    public static LinearGradientBrush AccentBrush(RectangleF rect, float lighten)
    {
        if (rect.Width < 1 || rect.Height < 1)
        {
            rect = new RectangleF(rect.X, rect.Y, Math.Max(1, rect.Width), Math.Max(1, rect.Height));
        }

        return new LinearGradientBrush(rect, Shade(Accent, lighten), Shade(Accent2, lighten), LinearGradientMode.ForwardDiagonal);
    }

    public static Color Shade(Color color, float amount)
    {
        if (amount == 0)
        {
            return color;
        }

        int target = amount > 0 ? 255 : 0;
        float t = Math.Abs(amount);
        return Color.FromArgb(color.A,
            (int)(color.R + (target - color.R) * t),
            (int)(color.G + (target - color.G) * t),
            (int)(color.B + (target - color.B) * t));
    }

    /// <summary>Cor sólida que aparece atrás do controle (sobe pelos pais transparentes).</summary>
    public static Color BackColorBehind(Control control)
    {
        for (var c = control.Parent; c is not null; c = c.Parent)
        {
            if (c.BackColor.A == 255)
            {
                return c.BackColor;
            }
        }

        return Background;
    }

    private static readonly string FontFamilyName = PickFont("Segoe UI Variable Text", "Segoe UI");
    private static readonly string DisplayFamilyName = PickFont("Segoe UI Variable Display", "Segoe UI");

    public static readonly Font Body = new(FontFamilyName, 9.75f);
    public static readonly Font BodyBold = new(FontFamilyName, 9.75f, FontStyle.Bold);
    public static readonly Font Small = new(FontFamilyName, 8.75f);
    public static readonly Font Title = new(DisplayFamilyName, 19f, FontStyle.Bold);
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

    public static Button Button(string text, bool primary = false) => new Controls.PillButton(text, primary);

    /// <summary>Chave liga/desliga (é uma <see cref="System.Windows.Forms.CheckBox"/>).</summary>
    public static CheckBox CheckBox(string text) => new Controls.ToggleSwitch(text);

    public static RadioButton Radio(string text) => new Controls.OptionButton(text);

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

    /// <summary>Barras de rolagem no tema atual (no tema escuro, as do Windows ficam escuras também).</summary>
    public static void ThemeScrollBars(Control control)
    {
        if (IsDark && control.IsHandleCreated)
        {
            _ = SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
        }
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

    [LibraryImport("uxtheme.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}
