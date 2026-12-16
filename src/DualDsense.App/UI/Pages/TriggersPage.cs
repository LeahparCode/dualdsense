using DualDsense.App.UI.Controls;
using DualDsense.Core.Triggers;

namespace DualDsense.App.UI.Pages;

/// <summary>Configuração dos gatilhos adaptativos L2 e R2, com efeito aplicado na hora.</summary>
internal sealed class TriggersPage : Page
{
    private readonly Card _gameBanner;
    private readonly Card _ds4Notice;
    private readonly TriggerEditor _left;
    private readonly TriggerEditor _right;

    public TriggersPage(AppController app)
        : base(app, "Gatilhos", "Efeitos adaptativos do L2 e do R2")
    {
        _gameBanner = AddCard("Um jogo está controlando os gatilhos",
            "Enquanto o jogo mandar comandos, ele tem prioridade sobre o seu perfil. Você pode devolver o controle ao perfil a qualquer momento.");
        var giveBack = Theme.Button("Voltar às minhas configurações", primary: true);
        giveBack.Click += (_, _) => App.ResetGameControl();
        _gameBanner.Add(giveBack);

        _ds4Notice = AddCard("O DualShock 4 não tem gatilhos adaptativos",
            "Estas configurações valem quando você usar um DualSense. Com o DualShock 4, L2 e R2 continuam funcionando normalmente, só sem resistência.");

        var leftCard = AddCard("Gatilho esquerdo (L2)", "O efeito é aplicado assim que você muda. Aperte o L2 para sentir.");
        _left = new TriggerEditor(leftCard);
        _left.Changed += c => App.UpdateActiveProfile(p => p with { LeftTrigger = c });

        var rightCard = AddCard("Gatilho direito (R2)");
        _right = new TriggerEditor(rightCard);
        _right.Changed += c => App.UpdateActiveProfile(p => p with { RightTrigger = c });

        var tools = AddCard("Atalhos");
        var copy = Theme.Button("Copiar L2 para R2");
        var swap = Theme.Button("Trocar L2 e R2");
        var clear = Theme.Button("Desligar os dois");
        tools.AddRow(copy, swap, clear);
        copy.Click += (_, _) => App.UpdateActiveProfile(p => p with { RightTrigger = p.LeftTrigger });
        swap.Click += (_, _) => App.UpdateActiveProfile(p => p with { LeftTrigger = p.RightTrigger, RightTrigger = p.LeftTrigger });
        clear.Click += (_, _) => App.UpdateActiveProfile(p => p with { LeftTrigger = TriggerConfig.Normal, RightTrigger = TriggerConfig.Normal });

        App.GameActivity += UpdateBanner;
        App.ControllersChanged += UpdateBanner;
    }

    protected override void LoadValues()
    {
        var profile = App.ActiveProfile;
        _left.Load(profile.LeftTrigger);
        _right.Load(profile.RightTrigger);
        UpdateBanner();
    }

    private void UpdateBanner()
    {
        if (!IsDisposed)
        {
            _gameBanner.Visible = App.GameHasControl;
            _ds4Notice.Visible = App.PrimaryController?.Device.HasAdaptiveTriggers == false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            App.GameActivity -= UpdateBanner;
            App.ControllersChanged -= UpdateBanner;
        }

        base.Dispose(disposing);
    }

    /// <summary>Editor de um gatilho: modo + parâmetros, montados a partir de <see cref="TriggerModeInfo"/>.</summary>
    private sealed class TriggerEditor
    {
        private readonly ComboBox _mode;
        private readonly ComboBox _customMode;
        private readonly Label _description;
        private readonly FlowLayoutPanel _parameters;
        private readonly List<FlatSlider> _sliders = [];
        private TriggerConfig _current = TriggerConfig.Normal;
        private TriggerMode? _builtMode;
        private bool _loading;

        public TriggerEditor(Card card)
        {
            _mode = Theme.Combo(260);
            _mode.AccessibleName = "Modo do gatilho";
            foreach (var info in TriggerModeInfo.All)
            {
                _mode.Items.Add(new ModeItem(info));
            }

            _customMode = Theme.Combo(200);
            _customMode.AccessibleName = "Modo cru";
            foreach (var custom in Enum.GetValues<CustomTriggerMode>())
            {
                _customMode.Items.Add(new CustomItem(custom));
            }

            var reset = Theme.Button("Valores padrão");
            card.AddRow(_mode, _customMode, reset);
            _description = card.Add(Theme.Paragraph(string.Empty, card.ContentWidth));
            _parameters = card.AddRow();

            _mode.SelectedIndexChanged += (_, _) =>
            {
                if (_loading || _mode.SelectedItem is not ModeItem item)
                {
                    return;
                }

                // Trocar de modo começa dos valores padrão do novo modo.
                Publish(item.Info.CreateDefault() with { CustomMode = _current.CustomMode });
            };

            _customMode.SelectedIndexChanged += (_, _) =>
            {
                if (!_loading && _customMode.SelectedItem is CustomItem item)
                {
                    Publish(_current with { CustomMode = item.Mode });
                }
            };

            reset.Click += (_, _) => Publish(TriggerModeInfo.Get(_current.Mode).CreateDefault() with { CustomMode = _current.CustomMode });
        }

        public event Action<TriggerConfig>? Changed;

        public void Load(TriggerConfig config)
        {
            _loading = true;
            try
            {
                bool rebuild = _builtMode != config.Mode;
                _current = config;
                var info = TriggerModeInfo.Get(config.Mode);
                _mode.SelectedItem = _mode.Items.Cast<ModeItem>().First(i => i.Info.Mode == info.Mode);
                _customMode.Visible = config.Mode == TriggerMode.CustomTriggerValue;
                _customMode.SelectedItem = _customMode.Items.Cast<CustomItem>().First(i => i.Mode == config.CustomMode);
                _description.Text = info.Description;

                if (rebuild)
                {
                    BuildSliders(info);
                    _builtMode = config.Mode;
                }

                for (int i = 0; i < _sliders.Count; i++)
                {
                    double value = i < config.Parameters.Length ? config.Parameters[i] : info.Parameters[i].Default;
                    _sliders[i].SetValueSilently(value);
                }
            }
            finally
            {
                _loading = false;
            }
        }

        private void BuildSliders(TriggerModeInfo info)
        {
            _parameters.SuspendLayout();
            foreach (var slider in _sliders)
            {
                slider.Dispose();
            }

            _sliders.Clear();
            _parameters.Controls.Clear();

            int width = info.Parameters.Count > 4 ? 190 : 280;
            foreach (var parameter in info.Parameters)
            {
                var slider = new FlatSlider
                {
                    Text = parameter.Name,
                    Minimum = parameter.Min,
                    Maximum = parameter.Max,
                    Step = parameter.Step,
                    Width = width,
                };
                slider.ValueCommitted += (_, _) => OnSliderCommitted();
                _sliders.Add(slider);
                _parameters.Controls.Add(slider);
            }

            _parameters.Visible = _sliders.Count > 0;
            _parameters.ResumeLayout();
        }

        private void OnSliderCommitted()
        {
            if (_loading)
            {
                return;
            }

            Publish(_current with { Parameters = _sliders.Select(s => s.Value).ToArray() });
        }

        private void Publish(TriggerConfig config)
        {
            if (config == _current)
            {
                return;
            }

            _current = config;
            Changed?.Invoke(config);
        }

        private sealed record ModeItem(TriggerModeInfo Info)
        {
            public override string ToString() => Info.Name;
        }

        private sealed record CustomItem(CustomTriggerMode Mode)
        {
            public override string ToString() => TriggerModeInfo.CustomModeName(Mode);
        }
    }
}
