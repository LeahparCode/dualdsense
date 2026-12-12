using System.Drawing.Drawing2D;
using DualDsense.Core.Protocol;
using DualDsense.Core.Settings;

namespace DualDsense.App.UI.Pages;

/// <summary>Barra de luz, LEDs de jogador e LED do microfone.</summary>
internal sealed class LightsPage : Page
{
    private static readonly string[] Presets =
    [
        "#2F6BFF", "#00C2FF", "#3DD68C", "#F5B942", "#FF7A1A", "#FF3B5C", "#B65CFF", "#FFFFFF",
    ];

    private readonly Swatch _current;
    private readonly Label _hex;
    private readonly CheckBox _battery;
    private readonly ComboBox _player;
    private readonly ComboBox _brightness;
    private readonly ComboBox _mic;

    public LightsPage(AppController app)
        : base(app, "Luzes")
    {
        var bar = AddCard("Barra de luz", "Escolha uma cor ou deixe a barra mostrar a bateria (verde cheia, vermelha vazia).");
        _current = new Swatch(Color.Black, 44) { AccessibleName = "Escolher cor personalizada" };
        _hex = Theme.Label(string.Empty, Theme.Mono, Theme.SubText);
        _hex.Margin = new Padding(4, 14, 16, 0);
        var pick = Theme.Button("Escolher cor…");
        bar.AddRow(_current, _hex, pick);

        var presetRow = bar.AddRow();
        foreach (string hex in Presets)
        {
            var color = ColorUtil.ParseHexOrDefault(hex, default);
            var swatch = new Swatch(Color.FromArgb(color.R, color.G, color.B), 28) { AccessibleName = $"Cor {hex}" };
            swatch.Click += (_, _) => SetColor(hex);
            presetRow.Controls.Add(swatch);
        }

        _battery = bar.Add(Theme.CheckBox("A barra de luz mostra o nível da bateria"));
        _battery.CheckedChanged += (_, _) =>
        {
            if (!Loading)
            {
                App.UpdateActiveProfile(p => p with { LightShowsBattery = _battery.Checked });
            }
        };

        pick.Click += (_, _) => PickColor();
        _current.Click += (_, _) => PickColor();

        var leds = AddCard("LEDs", "Os LEDs abaixo do touchpad indicam o número do jogador, como no PS5.");
        _player = Theme.Combo();
        _player.AccessibleName = "LEDs de jogador";
        _player.Items.AddRange(["Apagados", "Jogador 1", "Jogador 2", "Jogador 3", "Jogador 4", "Todos acesos"]);
        _brightness = Theme.Combo(140);
        _brightness.AccessibleName = "Brilho dos LEDs";
        _brightness.Items.AddRange(["Brilho alto", "Brilho médio", "Brilho baixo"]);
        leds.AddRow(_player, _brightness);

        leds.Add(Theme.Label("LED do microfone", Theme.Small, Theme.SubText));
        _mic = Theme.Combo();
        _mic.AccessibleName = "LED do microfone";
        _mic.Items.AddRange(["Apagado", "Aceso", "Piscando"]);
        leds.Add(_mic);
        leds.Add(Theme.Paragraph("Se o botão de microfone estiver controlando o microfone do Windows (em Configurações), o LED acende quando o microfone está mudo.", leds.ContentWidth));

        _player.SelectedIndexChanged += (_, _) =>
        {
            if (!Loading)
            {
                App.UpdateActiveProfile(p => p with { PlayerNumber = _player.SelectedIndex });
            }
        };
        _brightness.SelectedIndexChanged += (_, _) =>
        {
            if (!Loading)
            {
                App.UpdateActiveProfile(p => p with { LedBrightness = (LedBrightness)_brightness.SelectedIndex });
            }
        };
        _mic.SelectedIndexChanged += (_, _) =>
        {
            if (!Loading)
            {
                App.UpdateActiveProfile(p => p with { MicLed = (MicLedMode)_mic.SelectedIndex });
            }
        };
    }

    protected override void LoadValues()
    {
        var profile = App.ActiveProfile;
        var color = ColorUtil.ParseHexOrDefault(profile.LightColor, new Rgb(47, 107, 255));
        _current.Color = Color.FromArgb(color.R, color.G, color.B);
        _hex.Text = color.ToHex();
        _battery.Checked = profile.LightShowsBattery;
        _player.SelectedIndex = Math.Clamp(profile.PlayerNumber, 0, 5);
        _brightness.SelectedIndex = (int)profile.LedBrightness;
        _mic.SelectedIndex = (int)profile.MicLed;
    }

    private void PickColor()
    {
        using var dialog = new ColorDialog { FullOpen = true, Color = _current.Color, AnyColor = true };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            SetColor(new Rgb(dialog.Color.R, dialog.Color.G, dialog.Color.B).ToHex());
        }
    }

    private void SetColor(string hex) =>
        App.UpdateActiveProfile(p => p with { LightColor = hex, LightShowsBattery = false });

    /// <summary>Quadradinho de cor clicável e acessível pelo teclado.</summary>
    private sealed class Swatch : Button
    {
        private Color _color;

        public Swatch(Color color, int size)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            _color = color;
            Size = new Size(size, size);
            Margin = new Padding(0, 4, 8, 4);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
        }

        public Color Color
        {
            get => _color;
            set
            {
                _color = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Surface);
            using var path = Theme.RoundedRect(new RectangleF(1, 1, Width - 3, Height - 3), 6);
            using var brush = new SolidBrush(_color);
            using var pen = new Pen(Focused ? Theme.Accent : Theme.Border, Focused ? 2 : 1);
            g.FillPath(brush, path);
            g.DrawPath(pen, path);
        }
    }
}
