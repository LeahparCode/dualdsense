using System.Drawing.Drawing2D;
using DualDsense.Core.Protocol;

namespace DualDsense.App.UI.Controls;

/// <summary>
/// Desenho ao vivo do controle: analógicos, gatilhos, botões e toques. Só é redesenhado quando o
/// estado muda, e só enquanto a janela está aberta.
/// </summary>
internal sealed class ControllerView : Control
{
    private ControllerState _state = ControllerState.Neutral;
    private bool _connected;

    public ControllerView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Size = new Size(584, 250);
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Visualização do controle";
    }

    public void Update(in ControllerState state, bool connected)
    {
        if (connected == _connected && state == _state)
        {
            return;
        }

        _state = state;
        _connected = connected;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        float scale = Math.Min(Width / 584f, Height / 250f);
        g.ScaleTransform(scale, scale);

        if (!_connected)
        {
            TextRenderer.DrawText(g, "Conecte um DualSense por cabo USB ou Bluetooth.", Theme.Body,
                new Rectangle(0, 0, 584, 250), Theme.SubText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var s = _state;

        // Gatilhos e bumpers.
        DrawTrigger(g, new RectangleF(40, 14, 120, 16), "L2", s.L2);
        DrawTrigger(g, new RectangleF(424, 14, 120, 16), "R2", s.R2);
        DrawPill(g, new RectangleF(40, 40, 120, 20), "L1", s.IsPressed(Buttons.L1));
        DrawPill(g, new RectangleF(424, 40, 120, 20), "R1", s.IsPressed(Buttons.R1));

        // Touchpad com os toques.
        var pad = new RectangleF(200, 14, 184, 92);
        using (var path = Theme.RoundedRect(pad, 10))
        using (var fill = new SolidBrush(s.IsPressed(Buttons.Touchpad) ? Theme.Accent : Theme.SurfaceHover))
        using (var border = new Pen(Theme.Border))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        DrawTouch(g, pad, s.Touch1);
        DrawTouch(g, pad, s.Touch2);

        DrawPill(g, new RectangleF(170, 70, 24, 36), "", s.IsPressed(Buttons.Create));
        DrawPill(g, new RectangleF(390, 70, 24, 36), "", s.IsPressed(Buttons.Options));

        // Direcional.
        var d = s.DPad;
        bool up = d is DPad.Up or DPad.UpLeft or DPad.UpRight;
        bool down = d is DPad.Down or DPad.DownLeft or DPad.DownRight;
        bool left = d is DPad.Left or DPad.UpLeft or DPad.DownLeft;
        bool right = d is DPad.Right or DPad.UpRight or DPad.DownRight;
        DrawKey(g, new RectangleF(86, 76, 28, 28), "▲", up);
        DrawKey(g, new RectangleF(86, 136, 28, 28), "▼", down);
        DrawKey(g, new RectangleF(56, 106, 28, 28), "◀", left);
        DrawKey(g, new RectangleF(116, 106, 28, 28), "▶", right);

        // Botões de ação.
        DrawFace(g, 484, 90, "△", s.IsPressed(Buttons.Triangle));
        DrawFace(g, 484, 150, "✕", s.IsPressed(Buttons.Cross));
        DrawFace(g, 454, 120, "□", s.IsPressed(Buttons.Square));
        DrawFace(g, 514, 120, "○", s.IsPressed(Buttons.Circle));

        // Analógicos.
        DrawStick(g, new PointF(220, 176), s.LeftX, s.LeftY, s.IsPressed(Buttons.L3), "L3");
        DrawStick(g, new PointF(364, 176), s.RightX, s.RightY, s.IsPressed(Buttons.R3), "R3");

        DrawFace(g, 292, 140, "PS", s.IsPressed(Buttons.PS), 15);
        DrawPill(g, new RectangleF(276, 168, 32, 12), "", s.IsPressed(Buttons.Mute));
    }

    private static void DrawTrigger(Graphics g, RectangleF rect, string label, byte value)
    {
        using (var path = Theme.RoundedRect(rect, 6))
        using (var bg = new SolidBrush(Theme.SurfaceHover))
        {
            g.FillPath(bg, path);
        }

        if (value > 0)
        {
            var filled = rect with { Width = Math.Max(6, rect.Width * value / 255f) };
            using var path = Theme.RoundedRect(filled, 6);
            using var brush = new SolidBrush(Theme.Accent);
            g.FillPath(brush, path);
        }

        TextRenderer.DrawText(g, $"{label}  {value}", Theme.Small, Rectangle.Round(rect), Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static void DrawPill(Graphics g, RectangleF rect, string label, bool pressed)
    {
        using var path = Theme.RoundedRect(rect, Math.Min(rect.Width, rect.Height) / 2);
        using var brush = new SolidBrush(pressed ? Theme.Accent : Theme.SurfaceHover);
        using var border = new Pen(Theme.Border);
        g.FillPath(brush, path);
        g.DrawPath(border, path);
        if (label.Length > 0)
        {
            TextRenderer.DrawText(g, label, Theme.Small, Rectangle.Round(rect), Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    private static void DrawKey(Graphics g, RectangleF rect, string glyph, bool pressed)
    {
        using var path = Theme.RoundedRect(rect, 6);
        using var brush = new SolidBrush(pressed ? Theme.Accent : Theme.SurfaceHover);
        g.FillPath(brush, path);
        TextRenderer.DrawText(g, glyph, Theme.Small, Rectangle.Round(rect), Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static void DrawFace(Graphics g, float cx, float cy, string glyph, bool pressed, float radius = 14)
    {
        var rect = new RectangleF(cx - radius, cy - radius, radius * 2, radius * 2);
        using var brush = new SolidBrush(pressed ? Theme.Accent : Theme.SurfaceHover);
        using var border = new Pen(Theme.Border);
        g.FillEllipse(brush, rect);
        g.DrawEllipse(border, rect);
        TextRenderer.DrawText(g, glyph, Theme.Small, Rectangle.Round(rect), Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static void DrawStick(Graphics g, PointF center, byte x, byte y, bool pressed, string label)
    {
        const float radius = 36;
        var outer = new RectangleF(center.X - radius, center.Y - radius, radius * 2, radius * 2);
        using (var bg = new SolidBrush(Theme.SurfaceHover))
        using (var border = new Pen(pressed ? Theme.Accent : Theme.Border, pressed ? 2 : 1))
        {
            g.FillEllipse(bg, outer);
            g.DrawEllipse(border, outer);
        }

        float dx = (x - 127.5f) / 127.5f * (radius - 10);
        float dy = (y - 127.5f) / 127.5f * (radius - 10);
        using (var knob = new SolidBrush(pressed ? Theme.Accent : Theme.Text))
        {
            g.FillEllipse(knob, center.X + dx - 9, center.Y + dy - 9, 18, 18);
        }

        TextRenderer.DrawText(g, $"{label}  {x},{y}", Theme.Small, new Point((int)(center.X - radius), (int)(center.Y + radius + 4)), Theme.SubText);
    }

    private static void DrawTouch(Graphics g, RectangleF pad, TouchPoint touch)
    {
        if (!touch.Active)
        {
            return;
        }

        float x = pad.X + pad.Width * touch.X / TouchPoint.MaxX;
        float y = pad.Y + pad.Height * touch.Y / TouchPoint.MaxY;
        using var brush = new SolidBrush(Theme.Text);
        g.FillEllipse(brush, x - 6, y - 6, 12, 12);
    }
}
