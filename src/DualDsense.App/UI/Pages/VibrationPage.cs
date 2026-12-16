using System.Diagnostics;
using DualDsense.App.UI.Controls;

namespace DualDsense.App.UI.Pages;

/// <summary>Vibração: a que vem dos jogos e a gerada pelo som do PC.</summary>
internal sealed class VibrationPage : Page
{
    private readonly CheckBox _enabled;
    private readonly Label _status;
    private readonly Button _soundSettings;
    private readonly FlatSlider _intensity;
    private readonly FlatSlider _cutoff;
    private readonly FlatSlider _speaker;
    private readonly LevelMeter _meter;
    private readonly FlatSlider _rumble;

    public VibrationPage(AppController app)
        : base(app, "Vibração", "Vibração dos jogos e háptica gerada pelo som")
    {
        var audio = AddCard("Vibração pelo som do jogo",
            "O DualDsense escuta o som que sai do PC e transforma os graves (explosões, motores, tiros, música) em vibração. " +
            "No DualSense pelo cabo USB ela sai pelos atuadores hápticos, como no PS5. Pelo Bluetooth e no DualShock 4 usa os motores de vibração.");
        _enabled = audio.Add(Theme.CheckBox("Gerar vibração a partir do som"));
        _status = audio.Add(Theme.Label(string.Empty, Theme.Small, Theme.SubText));
        _status.MaximumSize = new Size(audio.ContentWidth, 0);
        _soundSettings = audio.Add(Theme.Button("Abrir configurações de som do Windows"));
        _soundSettings.Click += (_, _) => Process.Start(new ProcessStartInfo("control.exe", "mmsys.cpl") { UseShellExecute = true });

        _intensity = new FlatSlider { Text = "Intensidade", Minimum = 10, Maximum = 200, Step = 5, Width = 280, Format = v => $"{v:0}%" };
        _cutoff = new FlatSlider { Text = "Graves até", Minimum = 40, Maximum = 600, Step = 10, Width = 280, Format = v => $"{v:0} Hz" };
        audio.AddRow(_intensity, _cutoff);
        audio.Add(Theme.Paragraph("Com \"Graves até\" baixo, só impactos fortes vibram; mais alto, vozes e música também entram.", audio.ContentWidth));
        _meter = audio.Add(new LevelMeter { Width = audio.ContentWidth });

        _speaker = new FlatSlider { Text = "Som também no alto-falante do DualSense (USB)", Minimum = 0, Maximum = 100, Step = 5, Width = 576, Format = v => v <= 0 ? "Desligado" : $"{v:0}%" };
        audio.AddRow(_speaker);

        var games = AddCard("Vibração dos jogos", "A vibração que os próprios jogos pedem ao controle virtual (Xbox 360 ou DualShock 4).");
        _rumble = new FlatSlider { Text = "Intensidade da vibração", Minimum = 0, Maximum = 100, Step = 5, Width = 280, Format = v => $"{v:0}%" };
        games.AddRow(_rumble);

        _enabled.CheckedChanged += (_, _) =>
        {
            if (!Loading)
            {
                App.UpdateActiveProfile(p => p with { AudioHaptics = _enabled.Checked });
            }
        };
        _intensity.ValueCommitted += (_, _) => App.UpdateActiveProfile(p => p with { AudioHapticsIntensity = (int)_intensity.Value });
        _cutoff.ValueCommitted += (_, _) => App.UpdateActiveProfile(p => p with { AudioHapticsCutoff = (int)_cutoff.Value });
        _speaker.ValueCommitted += (_, _) => App.UpdateActiveProfile(p => p with { ControllerSpeakerVolume = (int)_speaker.Value });
        _rumble.ValueCommitted += (_, _) => App.UpdateActiveProfile(p => p with { RumbleIntensity = (int)_rumble.Value });

        App.AudioHaptics.StatusChanged += ShowStatus;
    }

    protected override void LoadValues()
    {
        var p = App.ActiveProfile;
        _enabled.Checked = p.AudioHaptics;
        _intensity.SetValueSilently(p.AudioHapticsIntensity);
        _cutoff.SetValueSilently(p.AudioHapticsCutoff);
        _speaker.SetValueSilently(p.ControllerSpeakerVolume);
        _rumble.SetValueSilently(p.RumbleIntensity);
        ShowStatus();
    }

    public override void Tick()
    {
        var (left, right) = App.AudioHaptics.Level;
        _meter.SetLevels(left, right);
    }

    private void ShowStatus()
    {
        var engine = App.AudioHaptics;
        _status.Text = engine.Status;
        bool problem = engine.ControllerIsDefaultOutput || engine.ControllerNeedsQuad || engine.Status.StartsWith("Não", StringComparison.Ordinal);
        _status.ForeColor = problem ? Theme.Warn : engine.Running ? Theme.Good : Theme.SubText;
        _soundSettings.Visible = engine.ControllerIsDefaultOutput || engine.ControllerNeedsQuad;
        _meter.Visible = _enabled.Checked;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            App.AudioHaptics.StatusChanged -= ShowStatus;
        }

        base.Dispose(disposing);
    }
}
