using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DualDsense.App.UI;

/// <summary>Cores, fontes e utilitários de desenho do DualDsense (tema escuro único).</summary>
internal static partial class Theme
{
    public static readonly Color Background = Color.FromArgb(14, 16, 21);
    public static readonly Color Sidebar = Color.FromArgb(19, 22, 29);
    public static readonly Color Surface = Color.FromArgb(25, 29, 38);
    public static readonly Color SurfaceHover = Color.FromArgb(33, 38, 50);
    public static readonly Color Border = Color.FromArgb(42, 48, 62);
    public static readonly Color Text = Color.FromArgb(234, 238, 247);
    public static readonly Color SubText = Color.FromArgb(150, 158, 178);
    public static readonly Color Accent = Color.FromArgb(47, 107, 255);
    public static readonly Color AccentHover = Color.FromArgb(78, 130, 255);
    public static readonly Color Good = Color.FromArgb(61, 214, 140);
    public static readonly Color Warn = Color.FromArgb(245, 185, 66);
    public static readonly Color Bad = Color.FromArgb(255, 92, 92);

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
            ForeColor = Text,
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

    /// <summary>Barra de título escura no Windows 10 (20H1+) e 11.</summary>
    public static void UseDarkTitleBar(IntPtr handle)
    {
        int enabled = 1;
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
