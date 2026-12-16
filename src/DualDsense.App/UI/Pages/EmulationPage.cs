using System.Diagnostics;
using DualDsense.App.Platform;
using DualDsense.App.UI.Controls;
using DualDsense.Core.Emulation;

namespace DualDsense.App.UI.Pages;

/// <summary>Tipo de controle virtual, zonas mortas, vibração e HidHide.</summary>
internal sealed class EmulationPage : Page
{
    private const string ViGEmUrl = "https://github.com/nefarius/ViGEmBus/releases/latest";
    private const string HidHideUrl = "https://github.com/nefarius/HidHide/releases/latest";

    private readonly RadioButton _xbox;
    private readonly RadioButton _ds4;
    private readonly RadioButton _none;
    private readonly Label _vigemStatus;
    private readonly Button _vigemInstall;
    private readonly FlatSlider _leftDeadzone;
    private readonly FlatSlider _rightDeadzone;
    private readonly FlatSlider _rumble;
    private readonly CheckBox _mapMute;
    private readonly Label _hidHideStatus;
    private readonly CheckBox _hide;
    private readonly Button _hidHideInstall;

    public EmulationPage(AppController app)
        : base(app, "Emulação", "Como os jogos enxergam o seu controle")
    {
        var mode = AddCard("Controle virtual", "Como os jogos vão enxergar o seu controle. Gatilhos adaptativos (DualSense) e luzes funcionam em todos os modos.");
        _xbox = mode.Add(Theme.Radio("Xbox 360 — funciona com quase todos os jogos de PC"));
        _ds4 = mode.Add(Theme.Radio("DualShock 4 — mantém giroscópio, touchpad e ícones do PlayStation"));
        _none = mode.Add(Theme.Radio("Desligada — os jogos usam o controle original (ex.: jogos com suporte nativo)"));
        _vigemStatus = mode.Add(Theme.Label(string.Empty, Theme.Small));
        _vigemInstall = Theme.Button("Baixar o ViGEmBus");
        var retry = Theme.Button("Verificar de novo");
        mode.AddRow(_vigemInstall, retry);

        _xbox.CheckedChanged += (_, _) => SetMode(_xbox, EmulationMode.Xbox360);
        _ds4.CheckedChanged += (_, _) => SetMode(_ds4, EmulationMode.DualShock4);
        _none.CheckedChanged += (_, _) => SetMode(_none, EmulationMode.None);
        _vigemInstall.Click += (_, _) => OpenUrl(ViGEmUrl);
        retry.Click += (_, _) =>
        {
            App.RetryEmulation();
            Reload();
        };

        var sticks = AddCard("Analógicos e vibração", "A zona morta ignora pequenos movimentos do analógico parado (drift).");
        _leftDeadzone = new FlatSlider { Text = "Zona morta esquerda", Minimum = 0, Maximum = 50, Step = 1, Width = 280, Format = v => $"{v:0}%" };
        _rightDeadzone = new FlatSlider { Text = "Zona morta direita", Minimum = 0, Maximum = 50, Step = 1, Width = 280, Format = v => $"{v:0}%" };
        _rumble = new FlatSlider { Text = "Intensidade da vibração", Minimum = 0, Maximum = 100, Step = 5, Width = 280, Format = v => $"{v:0}%" };
        sticks.AddRow(_leftDeadzone, _rightDeadzone);
        sticks.AddRow(_rumble);
        _mapMute = sticks.Add(Theme.CheckBox("Usar o botão de microfone como botão extra (Guide no Xbox, touchpad no DS4)"));

        _leftDeadzone.ValueCommitted += (_, _) => App.UpdateActiveProfile(p => p with { LeftDeadzone = _leftDeadzone.Value / 100 });
        _rightDeadzone.ValueCommitted += (_, _) => App.UpdateActiveProfile(p => p with { RightDeadzone = _rightDeadzone.Value / 100 });
        _rumble.ValueCommitted += (_, _) => App.UpdateActiveProfile(p => p with { RumbleIntensity = (int)_rumble.Value });
        _mapMute.CheckedChanged += (_, _) =>
        {
            if (!Loading)
            {
                App.UpdateActiveProfile(p => p with { MapMuteButton = _mapMute.Checked });
            }
        };

        var hide = AddCard("Evitar comandos em dobro (HidHide)",
            "Alguns jogos leem o controle original e o controle virtual ao mesmo tempo. O HidHide esconde o original dos jogos; o DualDsense continua vendo. O Windows vai pedir permissão de administrador ao aplicar.");
        _hidHideStatus = hide.Add(Theme.Label(string.Empty, Theme.Small));
        _hide = hide.Add(Theme.CheckBox("Esconder o controle original dos jogos"));
        _hidHideInstall = Theme.Button("Baixar o HidHide");
        hide.AddRow(_hidHideInstall);
        _hidHideInstall.Click += (_, _) => OpenUrl(HidHideUrl);
        _hide.CheckedChanged += (_, _) =>
        {
            if (Loading)
            {
                return;
            }

            if (App.Controllers.Count == 0)
            {
                MessageBox.Show(this, "Conecte o controle antes de aplicar.", "DualDsense", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Reload();
                return;
            }

            if (!App.ApplyHidHide(_hide.Checked))
            {
                MessageBox.Show(this, "Não foi possível aplicar o HidHide (permissão negada ou HidHide não instalado).",
                    "DualDsense", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Reload();
            }
        };
    }

    private void SetMode(RadioButton radio, EmulationMode mode)
    {
        if (!Loading && radio.Checked)
        {
            App.UpdateActiveProfile(p => p with { Emulation = mode });
        }
    }

    protected override void LoadValues()
    {
        var profile = App.ActiveProfile;
        _xbox.Checked = profile.Emulation == EmulationMode.Xbox360;
        _ds4.Checked = profile.Emulation == EmulationMode.DualShock4;
        _none.Checked = profile.Emulation == EmulationMode.None;

        bool vigem = App.ViGEm.IsAvailable;
        _vigemStatus.Text = vigem ? "ViGEmBus instalado e funcionando." : App.ViGEm.LastError ?? "ViGEmBus indisponível.";
        _vigemStatus.ForeColor = vigem ? Theme.Good : Theme.Warn;
        _vigemInstall.Visible = !vigem;

        _leftDeadzone.SetValueSilently(profile.LeftDeadzone * 100);
        _rightDeadzone.SetValueSilently(profile.RightDeadzone * 100);
        _rumble.SetValueSilently(profile.RumbleIntensity);
        _mapMute.Checked = profile.MapMuteButton;

        bool hidHide = HidHide.IsInstalled;
        _hidHideStatus.Text = hidHide ? "HidHide instalado." : "HidHide não encontrado. É opcional.";
        _hidHideStatus.ForeColor = hidHide ? Theme.Good : Theme.SubText;
        _hide.Enabled = hidHide;
        _hide.Checked = App.Settings.HideRealController;
        _hidHideInstall.Visible = !hidHide;
    }

    private static void OpenUrl(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
