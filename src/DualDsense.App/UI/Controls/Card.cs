using System.Drawing.Drawing2D;

namespace DualDsense.App.UI.Controls;

/// <summary>
/// Bloco com fundo e borda arredondada. O conteúdo vai em <see cref="Body"/>, empilhado de cima para baixo.
/// </summary>
internal sealed class Card : Panel
{
    public Card(string? title = null, string? description = null, int width = 620)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Background;
        Padding = new Padding(18, 14, 18, 14);
        Margin = new Padding(0, 0, 0, 14);
        Width = width;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        Body = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Surface,
            Location = new Point(Padding.Left, Padding.Top),
            MinimumSize = new Size(width - Padding.Horizontal, 0),
            MaximumSize = new Size(width - Padding.Horizontal, 0),
            Margin = Padding.Empty,
        };
        Controls.Add(Body);

        if (title is not null)
        {
            Body.Controls.Add(Theme.Label(title, Theme.Heading));
        }

        if (description is not null)
        {
            Body.Controls.Add(Theme.Paragraph(description, width - Padding.Horizontal));
        }
    }

    public FlowLayoutPanel Body { get; }

    public int ContentWidth => Width - Padding.Horizontal;

    public T Add<T>(T control)
        where T : Control
    {
        Body.Controls.Add(control);
        return control;
    }

    /// <summary>Linha horizontal de controles.</summary>
    public FlowLayoutPanel AddRow(params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            MaximumSize = new Size(ContentWidth, 0),
            BackColor = Color.Transparent,
            Margin = new Padding(0, 2, 0, 2),
        };
        row.Controls.AddRange(controls);
        Body.Controls.Add(row);
        return row;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.RoundedRect(rect, 14);
        using var fill = new SolidBrush(Theme.Surface);
        e.Graphics.FillPath(fill, path);

        // Borda com um leve brilho no topo, que some para baixo: dá volume sem pesar.
        var top = Theme.IsDark ? Theme.Shade(Theme.Border, 0.14f) : Theme.Border;
        using var border = new LinearGradientBrush(new RectangleF(0, 0, Width, Math.Max(2, Height)), top, Theme.Border, LinearGradientMode.Vertical);
        using var pen = new Pen(border);
        e.Graphics.DrawPath(pen, path);
    }
}
