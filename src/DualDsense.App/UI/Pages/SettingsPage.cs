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
    private readonly CheckBox _connectToast;
    private readonly CheckBox _autoUpdate;
    private readonly Label _updateStatus;
    private readonly Button _checkUpdate;
    private readonly Button _installUpdate;
    private readonly LinkLabel _releaseNotes;
    private readonly Image? _logo;

    public SettingsPage(AppController app)
        : base(app, "Configurações", "Inicialização, avisos, atualizações e créditos")
    {
        var general = AddCard("Geral");
        _startup = general.Add(Theme.CheckBox("Iniciar com o Windows"));
        _minimized = general.Add(Theme.CheckBox("Abrir minimizado na bandeja"));
        _closeToTray = general.Add(Theme.CheckBox("Fechar a janela mantém o DualDsense na bandeja"));
        _connectToast = general.Add(Theme.CheckBox("Mostrar avisos do controle (conectado, desconectado, carregando e bateria fraca)"));
        var toastExample = Theme.Button("Ver exemplo dos avisos");
        toastExample.Click += (_, _) =>
        {
            foreach (var example in ToastMessages.Examples(App.PrimaryController?.Device.ProductName ?? "DualSense"))
            {
                ConnectToast.Present(example);
            }
        };
        general.Add(toastExample);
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

        var updates = AddCard("Atualizações",
            "O DualDsense baixa a versão nova, confere se o arquivo é o mesmo publicado pela Leahpar Code e reabre já atualizado. " +
            "Suas configurações e perfis continuam iguais.");
        _autoUpdate = updates.Add(Theme.CheckBox("Procurar atualizações automaticamente"));
        _updateStatus = updates.Add(Theme.Label(string.Empty, Theme.Small, Theme.SubText));
        _updateStatus.MaximumSize = new Size(updates.ContentWidth, 0);
        _checkUpdate = Theme.Button("Procurar agora");
        _installUpdate = Theme.Button("Atualizar agora", primary: true);
        _releaseNotes = new LinkLabel
        {
            Text = "Ver novidades",
            Font = Theme.Small,
            AutoSize = true,
            LinkColor = Theme.AccentHover,
            ActiveLinkColor = Theme.Text,
            VisitedLinkColor = Theme.AccentHover,
            BackColor = Color.Transparent,
            Margin = new Padding(4, 12, 0, 0),
        };
        updates.AddRow(_installUpdate, _checkUpdate, _releaseNotes);
        _checkUpdate.Click += (_, _) => _ = App.Updates.CheckAsync(automatic: false);
        _installUpdate.Click += (_, _) => _ = App.Updates.InstallAsync();
        _releaseNotes.LinkClicked += (_, _) => Process.Start(new ProcessStartInfo(
            App.Updates.Release?.PageUrl is { Length: > 0 } url ? url : App.Updates.ReleasesPage) { UseShellExecute = true });
        _autoUpdate.CheckedChanged += (_, _) => Update(s => s with { CheckForUpdates = _autoUpdate.Checked });
        App.Updates.Changed += ShowUpdateState;
        ShowUpdateState();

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
            "Projeto independente desenvolvido pela Leahpar Code e gratuito para usar o DualSense/DualShock 4 no Windows, " +
            "sem nenhuma afiliação ou atribuição à Sony Interactive Entertainment. DualSense e PlayStation são marcas da Sony Interactive Entertainment.");
        var licenses = new LinkLabel
        {
            Text = "Licenças de terceiros",
            Font = Theme.Small,
            AutoSize = true,
            LinkColor = Theme.SubText,
            ActiveLinkColor = Theme.Text,
            VisitedLinkColor = Theme.SubText,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 2, 0, 0),
        };
        licenses.LinkClicked += (_, _) => ShowLicenses();
        about.Add(licenses);

        _startup.CheckedChanged += (_, _) => Update(s => s with { StartWithWindows = _startup.Checked });
        _minimized.CheckedChanged += (_, _) => Update(s => s with { StartMinimized = _minimized.Checked });
        _closeToTray.CheckedChanged += (_, _) => Update(s => s with { CloseToTray = _closeToTray.Checked });
        _micButton.CheckedChanged += (_, _) => Update(s => s with { MuteButtonControlsWindowsMic = _micButton.Checked });
        _connectToast.CheckedChanged += (_, _) => Update(s => s with { ShowConnectToast = _connectToast.Checked });
        _idle.ValueChanged += (_, _) => Update(s => s with { IdleDisconnectMinutes = (int)_idle.Value });
        _lowBattery.ValueChanged += (_, _) => Update(s => s with { LowBatteryWarning = (int)_lowBattery.Value });
    }

    private void ShowLicenses()
    {
        using var stream = typeof(SettingsPage).Assembly.GetManifestResourceStream("THIRD-PARTY-NOTICES.md");
        string text = stream is null ? string.Empty : new StreamReader(stream).ReadToEnd();
        MessageBox.Show(this, text.Replace("# ", string.Empty).Replace("## ", string.Empty), "Licenças de terceiros",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private static Image? LoadLogo()
    {
        // A logo completa tem o nome em branco: no tema claro usamos só o escudo.
        using var stream = typeof(SettingsPage).Assembly.GetManifestResourceStream(Theme.IsDark ? "LeahparCode.png" : "LeahparHero.png");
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
            App.Updates.Changed -= ShowUpdateState;
            _logo?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void ShowUpdateState()
    {
        var updater = App.Updates;
        string edition = Updates.Updater.IsFullEdition ? "edição completa" : "edição leve";
        _updateStatus.Text = updater.Message.Length > 0
            ? updater.Message
            : $"Versão instalada: v{Updates.Updater.CurrentVersion.ToString(3)} ({edition}).";
        _updateStatus.ForeColor = updater.State switch
        {
            Updates.UpdateState.Available => Theme.Good,
            Updates.UpdateState.Failed => Theme.Warn,
            _ => Theme.SubText,
        };

        bool hasRelease = updater.Release is not null;
        _installUpdate.Visible = hasRelease;
        _installUpdate.Enabled = hasRelease && !updater.Busy;
        _installUpdate.Text = updater.Release is { } r ? $"Atualizar para a v{r.Version.ToString(3)}" : "Atualizar agora";
        _releaseNotes.Visible = hasRelease;
        _checkUpdate.Enabled = !updater.Busy;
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
        _connectToast.Checked = s.ShowConnectToast;
        _autoUpdate.Checked = s.CheckForUpdates;
        _idle.Value = Math.Clamp(s.IdleDisconnectMinutes, 0, 240);
        _lowBattery.Value = Math.Clamp(s.LowBatteryWarning, 0, 50);
    }
}
