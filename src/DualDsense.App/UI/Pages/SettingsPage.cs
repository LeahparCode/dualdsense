using System.Diagnostics;
using System.Reflection;
using DualDsense.Core.Settings;

namespace DualDsense.App.UI.Pages;

/// <summary>Preferências gerais do app.</summary>
internal sealed class SettingsPage : Page
{
    private readonly CheckBox _startup;
    private readonly CheckBox _minimized;
    private readonly CheckBox _closeToTray;
    private readonly NumericUpDown _idle;
    private readonly NumericUpDown _lowBattery;
    private readonly CheckBox _micButton;
    private readonly Image? _logo;

    public SettingsPage(AppController app)
        : base(app, "Configurações")
    {
        var general = AddCard("Geral");
        _startup = general.Add(Theme.CheckBox("Iniciar com o Windows"));
        _minimized = general.Add(Theme.CheckBox("Abrir minimizado na bandeja"));
        _closeToTray = general.Add(Theme.CheckBox("Fechar a janela mantém o DualDsense na bandeja"));
        general.Add(Theme.Paragraph("Na bandeja o DualDsense fecha a janela por completo e libera a memória dela; só os controles continuam rodando.", general.ContentWidth));

        var battery = AddCard("Bateria e Bluetooth");
        _idle = Theme.Number(0, 240);
        _idle.AccessibleName = "Minutos parado até desligar";
        battery.AddRow(Theme.Label("Desligar o controle Bluetooth após"), _idle, Theme.Label("minutos parado (0 = nunca)", Theme.Small, Theme.SubText));
        _lowBattery = Theme.Number(0, 50);
        _lowBattery.AccessibleName = "Aviso de bateria fraca";
        battery.AddRow(Theme.Label("Avisar quando a bateria chegar a"), _lowBattery, Theme.Label("% (0 = não avisar)", Theme.Small, Theme.SubText));

        var mic = AddCard("Microfone");
        _micButton = mic.Add(Theme.CheckBox("O botão de microfone do controle liga e desliga o microfone do Windows"));

        var files = AddCard("Arquivos");
        var openFolder = Theme.Button("Abrir pasta de configurações");
        files.Add(openFolder);
        openFolder.Click += (_, _) =>
        {
            Directory.CreateDirectory(SettingsStore.DefaultDirectory);
            Process.Start(new ProcessStartInfo(SettingsStore.DefaultDirectory) { UseShellExecute = true });
        };

        // Créditos com a logo da Leahpar Code.
        var credits = AddCard();
        _logo = LoadLogo();
        var logoBox = new PictureBox
        {
            Image = _logo,
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(112, 112),
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 18, 0),
            AccessibleName = "Logo da Leahpar Code",
            AccessibleRole = AccessibleRole.Graphic,
        };
        var creditText = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 22, 0, 0),
        };
        creditText.Controls.Add(Theme.Label("Desenvolvido por", Theme.Small, Theme.SubText));
        creditText.Controls.Add(Theme.Label("Leahpar Code", Theme.Title));
        var site = new LinkLabel
        {
            Text = "leahparcode.onrender.com",
            Font = Theme.Body,
            AutoSize = true,
            LinkColor = Theme.AccentHover,
            ActiveLinkColor = Theme.Text,
            VisitedLinkColor = Theme.AccentHover,
            BackColor = Color.Transparent,
            Margin = new Padding(2, 2, 0, 2),
        };
        site.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo("https://leahparcode.onrender.com") { UseShellExecute = true });
        creditText.Controls.Add(site);
        creditText.Controls.Add(Theme.Label("© 2026 Leahpar Code", Theme.Small, Theme.SubText));
        credits.AddRow(logoBox, creditText);

        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0";
        var about = AddCard($"Sobre o DualDsense {version}",
            "Programa independente e gratuito para usar o DualSense no Windows. Não é afiliado à Sony Interactive Entertainment nem ao DSX/DualSenseX. " +
            "DualSense e PlayStation são marcas da Sony Interactive Entertainment.");
        about.Add(Theme.Paragraph("Usa HidSharp (Apache 2.0) e Nefarius.ViGEm.Client (MIT). A emulação precisa do driver ViGEmBus e o ocultamento, do HidHide, ambos de Nefarius.", about.ContentWidth));

        _startup.CheckedChanged += (_, _) => Update(s => s with { StartWithWindows = _startup.Checked });
        _minimized.CheckedChanged += (_, _) => Update(s => s with { StartMinimized = _minimized.Checked });
        _closeToTray.CheckedChanged += (_, _) => Update(s => s with { CloseToTray = _closeToTray.Checked });
        _micButton.CheckedChanged += (_, _) => Update(s => s with { MuteButtonControlsWindowsMic = _micButton.Checked });
        _idle.ValueChanged += (_, _) => Update(s => s with { IdleDisconnectMinutes = (int)_idle.Value });
        _lowBattery.ValueChanged += (_, _) => Update(s => s with { LowBatteryWarning = (int)_lowBattery.Value });
    }

    private static Image? LoadLogo()
    {
        using var stream = typeof(SettingsPage).Assembly.GetManifestResourceStream("LeahparCode.png");
        if (stream is null)
        {
            return null;
        }

        // Copia para um Bitmap próprio: o Image.FromStream exige o stream aberto enquanto a imagem existir.
        using var loaded = Image.FromStream(stream);
        return new Bitmap(loaded);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _logo?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void Update(Func<AppSettings, AppSettings> change)
    {
        if (!Loading)
        {
            App.UpdateSettings(change);
        }
    }

    protected override void LoadValues()
    {
        var s = App.Settings;
        _startup.Checked = s.StartWithWindows;
        _minimized.Checked = s.StartMinimized;
        _closeToTray.Checked = s.CloseToTray;
        _micButton.Checked = s.MuteButtonControlsWindowsMic;
        _idle.Value = Math.Clamp(s.IdleDisconnectMinutes, 0, 240);
        _lowBattery.Value = Math.Clamp(s.LowBatteryWarning, 0, 50);
    }
}
