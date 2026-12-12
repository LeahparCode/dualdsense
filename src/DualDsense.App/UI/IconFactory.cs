using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DualDsense.App.UI;

/// <summary>Desenha o ícone da bandeja: o controle, com um ponto de bateria colorido.</summary>
internal static partial class IconFactory
{
    public static Icon AppIcon { get; } = LoadAppIcon();

    /// <summary>Cria um ícone de bandeja. Destrua o anterior com <see cref="Destroy"/> para não vazar handles.</summary>
    public static Icon CreateTrayIcon(bool connected, int batteryPercent, bool charging)
    {
        int size = Math.Max(16, SystemInformation.SmallIconSize.Width);
        using var bitmap = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            float s = size / 16f;

            var body = connected ? Theme.Accent : Color.FromArgb(120, 128, 145);
            using (var brush = new SolidBrush(body))
            {
                using var path = Theme.RoundedRect(new RectangleF(1 * s, 4 * s, 14 * s, 6 * s), 3 * s);
                g.FillPath(brush, path);
                g.FillEllipse(brush, 1 * s, 7 * s, 5 * s, 7 * s);
                g.FillEllipse(brush, 10 * s, 7 * s, 5 * s, 7 * s);
            }

            if (connected && batteryPercent >= 0)
            {
                var dot = charging ? Theme.Accent : Theme.BatteryColor(batteryPercent);
                using var outline = new SolidBrush(Color.FromArgb(14, 16, 21));
                using var fill = new SolidBrush(charging ? Theme.Good : dot);
                g.FillEllipse(outline, 9 * s, 0, 7 * s, 7 * s);
                g.FillEllipse(fill, 10 * s, 1 * s, 5 * s, 5 * s);
            }
        }

        return Icon.FromHandle(bitmap.GetHicon());
    }

    public static void Destroy(Icon? icon)
    {
        if (icon is null || ReferenceEquals(icon, AppIcon))
        {
            return;
        }

        IntPtr handle = icon.Handle;
        icon.Dispose();
        DestroyIcon(handle);
    }

    private static Icon LoadAppIcon()
    {
        try
        {
            return Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException)
        {
            return SystemIcons.Application;
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(IntPtr handle);
}
