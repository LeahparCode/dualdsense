using System.Drawing.Drawing2D;

namespace DualDsense.App.UI.Controls;

/// <summary>Medidor da vibração gerada pelo som: uma barra para cada lado do controle.</summary>
internal sealed class LevelMeter : Control
{
    private float _left;
    private float _right;

    public LevelMeter()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        Height = 48;
        Width = 300;
        Margin = new Padding(0, 4, 0, 6);
        AccessibleRole = AccessibleRole.Indicator;
        AccessibleName = "Força da vibração";
    }

    /// <summary>Valores de 0 a 255, como os motores.</summary>
    public void SetLevels(byte left, byte right)
    {
        float l = left / 255f;
        float r = right / 255f;
        if (Math.Abs(l - _left) < 0.01f && Math.Abs(r - _right) < 0.01f)
        {
            return;
        }

        _left = l;
        _right = r;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.BackColorBehind(this));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        DrawBar(g, "E", _left, 4);
        DrawBar(g, "D", _right, Height / 2 + 2);
    }

    private void DrawBar(Graphics g, string label, float value, int y)
    {
        const int labelWidth = 18;
        TextRenderer.DrawText(g, label, Theme.Small, new Rectangle(0, y, labelWidth, 18), Theme.SubText,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        var track = new RectangleF(labelWidth, y + 5, Width - labelWidth - 2, 8);
        using (var path = Theme.RoundedRect(track, 4))
        using (var brush = new SolidBrush(Theme.IsDark ? Theme.Raised : Theme.Border))
        {
            g.FillPath(brush, path);
        }

        if (value > 0.01f)
        {
            var fill = new RectangleF(track.X, track.Y, Math.Max(8, track.Width * value), track.Height);
            using var path = Theme.RoundedRect(fill, 4);
            using var brush = Theme.AccentBrush(track, 0);
            g.FillPath(brush, path);
        }
    }
}
