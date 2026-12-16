using System.Drawing.Drawing2D;

namespace DualDsense.App.UI;

/// <summary>Ícones da interface, desenhados em vetor (nítidos em qualquer escala e sem arquivos de imagem).</summary>
internal enum Glyph
{
    Controller,
    Triggers,
    Lights,
    Vibration,
    Emulation,
    Games,
    Settings,
    Sun,
    Moon,
}

internal static class Glyphs
{
    /// <summary>Desenha o ícone dentro de <paramref name="box"/> (os desenhos usam uma grade de 20×20).</summary>
    public static void Draw(Graphics g, Glyph glyph, RectangleF box, Color color)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Math.Min(box.Width, box.Height) / 20f;
        g.TranslateTransform(box.X + (box.Width - 20 * s) / 2, box.Y + (box.Height - 20 * s) / 2);
        g.ScaleTransform(s, s);

        using var pen = new Pen(color, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var brush = new SolidBrush(color);
        switch (glyph)
        {
            case Glyph.Controller:
                using (var body = Theme.RoundedRect(new RectangleF(1.8f, 5.2f, 16.4f, 10.2f), 5f))
                {
                    g.DrawPath(pen, body);
                }

                g.DrawLine(pen, 4.9f, 10.3f, 8.3f, 10.3f);
                g.DrawLine(pen, 6.6f, 8.6f, 6.6f, 12f);
                g.FillEllipse(brush, 12.2f, 8.2f, 2.2f, 2.2f);
                g.FillEllipse(brush, 14.2f, 10.4f, 2.2f, 2.2f);
                break;

            case Glyph.Triggers:
                g.DrawLine(pen, 3f, 6.5f, 17f, 6.5f);
                g.DrawLine(pen, 3f, 13.5f, 17f, 13.5f);
                FillKnob(g, brush, 12.5f, 6.5f);
                FillKnob(g, brush, 7f, 13.5f);
                break;

            case Glyph.Lights:
            case Glyph.Sun:
                g.DrawEllipse(pen, 6.6f, 6.6f, 6.8f, 6.8f);
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4;
                    float cx = 10, cy = 10;
                    g.DrawLine(pen, cx + (float)Math.Cos(a) * 5.7f, cy + (float)Math.Sin(a) * 5.7f,
                        cx + (float)Math.Cos(a) * 7.8f, cy + (float)Math.Sin(a) * 7.8f);
                }

                break;

            case Glyph.Vibration:
                // Onda sonora: barras de alturas diferentes, como um equalizador.
                float[] heights = [5f, 10f, 15f, 9f, 4f];
                for (int i = 0; i < heights.Length; i++)
                {
                    float x = 3.2f + i * 3.4f;
                    g.DrawLine(pen, x, 10 - heights[i] / 2, x, 10 + heights[i] / 2);
                }

                break;

            case Glyph.Emulation:
                using (var back = Theme.RoundedRect(new RectangleF(2.5f, 2.5f, 10f, 10f), 2.5f))
                using (var front = Theme.RoundedRect(new RectangleF(7.5f, 7.5f, 10f, 10f), 2.5f))
                {
                    g.DrawPath(pen, back);
                    g.DrawPath(pen, front);
                }

                break;

            case Glyph.Games:
                using (var frame = Theme.RoundedRect(new RectangleF(2.2f, 3.6f, 15.6f, 12.8f), 3.2f))
                {
                    g.DrawPath(pen, frame);
                }

                g.FillPolygon(brush, [new PointF(8.4f, 7.3f), new PointF(8.4f, 12.7f), new PointF(12.9f, 10f)]);
                break;

            case Glyph.Settings:
                var teeth = new PointF[32];
                for (int i = 0; i < teeth.Length; i++)
                {
                    double a = (i + 0.5) * 2 * Math.PI / teeth.Length;
                    float r = i % 4 < 2 ? 8f : 6.1f;
                    teeth[i] = new PointF(10 + (float)Math.Cos(a) * r, 10 + (float)Math.Sin(a) * r);
                }

                g.DrawPolygon(pen, teeth);
                g.DrawEllipse(pen, 7.4f, 7.4f, 5.2f, 5.2f);
                break;

            case Glyph.Moon:
                using (var moon = new GraphicsPath())
                using (var bite = new GraphicsPath())
                {
                    moon.AddEllipse(3f, 3f, 14f, 14f);
                    bite.AddEllipse(7.5f, 0.5f, 13f, 13f);
                    using var region = new Region(moon);
                    region.Exclude(bite);
                    g.FillRegion(brush, region);
                }

                break;
        }

        g.Restore(state);
    }

    private static void FillKnob(Graphics g, Brush brush, float x, float y) => g.FillEllipse(brush, x - 2.6f, y - 2.6f, 5.2f, 5.2f);
}
