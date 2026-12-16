using System.Drawing.Drawing2D;
using DualDsense.App.UI.Controls;
using DualDsense.Core.Protocol;
using DualDsense.Core.Settings;

namespace DualDsense.App.UI.Pages;

/// <summary>Barra de luz (cor, efeitos, velocidade e brilho), LEDs de jogador e LED do microfone.</summary>
internal sealed class LightsPage : Page
{
    private static readonly string[] Presets =
    [
        "#2F6BFF", "#00C2FF", "#3DD68C", "#F5B942", "#FF7A1A", "#FF3B5C", "#B65CFF", "#FFFFFF",
    ];

    private static readonly (LightEffect Effect, string Name, string Description)[] Effects =
    [
        (LightEffect.Static, "Cor fixa", "A barra fica sempre na cor escolhida."),
        (LightEffect.Rainbow, "Arco-íris", "Passa por todas as cores, sem parar."),
        (LightEffect.Breathing, "Respiração", "A cor acende e apaga devagar."),
        (LightEffect.TwoColors, "Alternar duas cores", "Vai e volta suavemente entre a cor 1 e a cor 2."),
        (LightEffect.Strobe, "Piscar", "Pisca a cor escolhida."),
        (LightEffect.Battery, "Mostrar bateria", "Verde com a bateria cheia, amarela no meio e vermelha quando está acabando."),
    ];

    private readonly LightPreview _preview;
    private readonly ComboBox _effect;
    private readonly Label _effectDescription;
    private readonly Swatch _color1;
    private readonly Swatch _color2;
    private readonly Label _hex1;
    private readonly Label _hex2;
    private readonly FlowLayoutPanel _color2Row;
    private readonly FlatSlider _speed;
    private readonly FlatSlider _brightness;
    private readonly ComboBox _player;
    private readonly ComboBox _ledBrightness;
    private readonly ComboBox _mic;

    public LightsPage(AppController app)
        : base(app, "Luzes", "Barra de luz, efeitos e LEDs do jogador")
    {
        var bar = AddCard("Barra de luz", "Escolha a cor e um efeito. A prévia abaixo mostra exatamente o que o controle vai fazer.");
        _preview = bar.Add(new LightPreview { Width = bar.ContentWidth, Height = 34 });

        _effect = Theme.Combo(220);
        _effect.AccessibleName = "Efeito da barra de luz";
        foreach (var e in Effects)
        {
            _effect.Items.Add(e.Name);
        }

        var effectLabel = Theme.Label("Efeito", Theme.Small, Theme.SubText);
        effectLabel.Margin = new Padding(0, 9, 8, 0);
        bar.AddRow(effectLabel, _effect);
        _effectDescription = bar.Add(Theme.Paragraph(string.Empty, bar.ContentWidth));

        _color1 = new Swatch(Color.Black, 36) { AccessibleName = "Cor 1" };
        _hex1 = MonoLabel();
        var pick1 = Theme.Button("Escolher cor 1…");
        bar.AddRow(_color1, _hex1, pick1);

        var presetRow = bar.AddRow();
        foreach (string hex in Presets)
        {
            var color = ColorUtil.ParseHexOrDefault(hex, default);
            var swatch = new Swatch(Color.FromArgb(color.R, color.G, color.B), 26) { AccessibleName = $"Cor {hex}" };
            swatch.Click += (_, _) => App.UpdateActiveProfile(p => p with
            {
                LightColor = hex,
                LightEffect = p.LightEffect == LightEffect.Battery ? LightEffect.Static : p.LightEffect,
            });
            presetRow.Controls.Add(swatch);
        }

        _color2 = new Swatch(Color.Black, 36) { AccessibleName = "Cor 2" };
        _hex2 = MonoLabel();
        var pick2 = Theme.Button("Escolher cor 2…");
        _color2Row = bar.AddRow(_color2, _hex2, pick2);

        _speed = new FlatSlider { Text = "Velocidade", Minimum = LightEffects.MinSpeed, Maximum = LightEffects.MaxSpeed, Step = 1, Width = 280 };
        _brightness = new FlatSlider { Text = "Brilho da barra", Minimum = 5, Maximum = 100, Step = 5, Width = 280, Format = v => $"{v:0}%" };
        bar.AddRow(_speed, _brightness);

        _effect.SelectedIndexChanged += (_, _) =>
        {
            if (!Loading && _effect.SelectedIndex >= 0)
            {
                App.UpdateActiveProfile(p => p with { LightEffect = Effects[_effect.SelectedIndex].Effect });
            }
        };
        pick1.Click += (_, _) => PickColor(1);
        _color1.Click += (_, _) => PickColor(1);
        pick2.Click += (_, _) => PickColor(2);
        _color2.Click += (_, _) => PickColor(2);
        _speed.ValueCommitted += (_, _) => App.UpdateActiveProfile(p => p with { LightSpeed = (int)_speed.Value });
        _brightness.ValueCommitted += (_, _) => App.UpdateActiveProfile(p => p with { LightBrightness = (int)_brightness.Value });

        var leds = AddCard("LEDs (só DualSense)", "Os LEDs abaixo do touchpad indicam o número do jogador, como no PS5. No automático, cada controle mostra o próprio número (o mesmo do aviso de conexão). O DualShock 4 não tem esses LEDs nem o de microfone; nele vale só a barra de luz.");
        _player = Theme.Combo(250);
        _player.AccessibleName = "LEDs de jogador";
        _player.Items.AddRange(["Automático (número do controle)", "Apagados", "Jogador 1", "Jogador 2", "Jogador 3", "Jogador 4", "Todos acesos"]);
        _ledBrightness = Theme.Combo(140);
        _ledBrightness.AccessibleName = "Brilho dos LEDs";
        _ledBrightness.Items.AddRange(["Brilho alto", "Brilho médio", "Brilho baixo"]);
        leds.AddRow(_player, _ledBrightness);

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
                App.UpdateActiveProfile(p => p with { PlayerNumber = _player.SelectedIndex - 1 }); // 0 = automático (-1)
            }
        };
        _ledBrightness.SelectedIndexChanged += (_, _) =>
        {
            if (!Loading)
            {
                App.UpdateActiveProfile(p => p with { LedBrightness = (LedBrightness)_ledBrightness.SelectedIndex });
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

    private static Label MonoLabel()
    {
        var label = Theme.Label(string.Empty, Theme.Mono, Theme.SubText);
        label.Margin = new Padding(4, 12, 12, 0);
        return label;
    }

    protected override void LoadValues()
    {
        var profile = App.ActiveProfile;
        var c1 = profile.PrimaryColor;
        var c2 = profile.SecondaryColor;
        _color1.Color = Color.FromArgb(c1.R, c1.G, c1.B);
        _color2.Color = Color.FromArgb(c2.R, c2.G, c2.B);
        _hex1.Text = c1.ToHex();
        _hex2.Text = c2.ToHex();

        int index = Array.FindIndex(Effects, e => e.Effect == profile.LightEffect);
        _effect.SelectedIndex = Math.Max(0, index);
        _effectDescription.Text = Effects[Math.Max(0, index)].Description;

        // Mostra só o que o efeito usa.
        _color2Row.Visible = profile.LightEffect == LightEffect.TwoColors;
        _speed.Visible = LightEffects.IsAnimated(profile.LightEffect);
        _speed.SetValueSilently(profile.LightSpeed);
        _brightness.SetValueSilently(profile.LightBrightness);

        _player.SelectedIndex = Math.Clamp(profile.PlayerNumber + 1, 0, 6);
        _ledBrightness.SelectedIndex = (int)profile.LedBrightness;
        _mic.SelectedIndex = (int)profile.MicLed;
    }

    public override void Tick()
    {
        int battery = App.PrimaryController?.Device.State.BatteryPercent ?? 70;
        var rgb = App.ActiveProfile.LightColorAt(Environment.TickCount64, battery < 0 ? 70 : battery);
        _preview.Color = Color.FromArgb(rgb.R, rgb.G, rgb.B);
    }

    private void PickColor(int which)
    {
        var current = which == 1 ? _color1.Color : _color2.Color;
        using var dialog = new ColorDialog { FullOpen = true, Color = current, AnyColor = true };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        string hex = new Rgb(dialog.Color.R, dialog.Color.G, dialog.Color.B).ToHex();
        App.UpdateActiveProfile(p => which == 1
            ? p with { LightColor = hex, LightEffect = p.LightEffect == LightEffect.Battery ? LightEffect.Static : p.LightEffect }
            : p with { LightColor2 = hex });
    }

    /// <summary>Faixa que imita a barra de luz, com brilho em volta.</summary>
    private sealed class LightPreview : Control
    {
        private Color _color = Color.Black;

        public LightPreview()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw, true);
            Margin = new Padding(0, 4, 0, 10);
            AccessibleRole = AccessibleRole.Graphic;
            AccessibleName = "Prévia da barra de luz";
        }

        public Color Color
        {
            get => _color;
            set
            {
                if (value != _color)
                {
                    _color = value;
                    Invalidate();
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Surface);
            var bar = new RectangleF(8, Height / 2f - 5, Width - 16, 10);
            using (var glowPath = Theme.RoundedRect(RectangleF.Inflate(bar, 6, 8), 14))
            using (var glow = new SolidBrush(Color.FromArgb(60, _color)))
            {
                g.FillPath(glow, glowPath);
            }

            using var path = Theme.RoundedRect(bar, 5);
            using var brush = new SolidBrush(_color.R + _color.G + _color.B < 20 ? Theme.Border : _color);
            g.FillPath(brush, path);
        }
    }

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
