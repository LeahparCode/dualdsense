using DualDsense.App.Platform;

namespace DualDsense.App.UI.Pages;

/// <summary>Integração com jogos e mods: UDP (formato DSX) e arquivo de texto (DualSenseX 1.x).</summary>
internal sealed class GamesPage : Page
{
    private readonly CheckBox _udpEnabled;
    private readonly NumericUpDown _port;
    private readonly Label _udpStatus;
    private readonly CheckBox _dsxFiles;
    private readonly Label _textStatus;
    private readonly Button _stopText;
    private readonly Label _gameStatus;

    public GamesPage(AppController app)
        : base(app, "Jogos e mods")
    {
        var status = AddCard("Agora");
        _gameStatus = status.Add(Theme.Label(string.Empty, Theme.BodyBold));
        var giveBack = Theme.Button("Devolver controle ao perfil");
        giveBack.Click += (_, _) => App.ResetGameControl();
        status.Add(giveBack);

        var udp = AddCard("Mods com gatilhos adaptativos (UDP)",
            "Mods feitos para o DSX/DualSenseX conversam por UDP no próprio PC. O DualDsense entende o mesmo formato, então esses mods funcionam sem mudanças. Feche o DSX se ele estiver aberto, porque os dois usam a mesma porta.");
        _udpEnabled = udp.Add(Theme.CheckBox("Receber comandos de jogos e mods"));
        _port = Theme.Number(1024, 65535);
        _port.AccessibleName = "Porta UDP";
        var apply = Theme.Button("Aplicar porta");
        udp.AddRow(Theme.Label("Porta:"), _port, apply);
        _udpStatus = udp.Add(Theme.Label(string.Empty, Theme.Small));
        _dsxFiles = udp.Add(Theme.CheckBox($"Avisar a porta aos mods do DSX (grava {DsxCompatibility.PortFile})"));

        _udpEnabled.CheckedChanged += (_, _) =>
        {
            if (!Loading)
            {
                App.UpdateSettings(s => s with { UdpEnabled = _udpEnabled.Checked });
            }
        };
        _dsxFiles.CheckedChanged += (_, _) =>
        {
            if (!Loading)
            {
                App.UpdateSettings(s => s with { DsxCompatibilityFiles = _dsxFiles.Checked });
            }
        };
        apply.Click += (_, _) => App.UpdateSettings(s => s with { UdpPort = (int)_port.Value });

        var text = AddCard("Jogos antigos (arquivo de texto)",
            "Jogos feitos para o DualSenseX 1.x escrevem os gatilhos num arquivo .txt e abrem o app com um .bat. No .bat do jogo, troque DualSenseX.exe por DualDsense.exe; os argumentos --GameName e --FileLocation são os mesmos.");
        _textStatus = text.Add(Theme.Label(string.Empty, Theme.Small));
        var open = Theme.Button("Escolher arquivo…");
        _stopText = Theme.Button("Parar");
        text.AddRow(open, _stopText);
        open.Click += (_, _) =>
        {
            using var dialog = new OpenFileDialog { Filter = "Arquivo de texto (*.txt)|*.txt|Todos os arquivos (*.*)|*.*", Title = "Arquivo de gatilhos do jogo" };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                App.StartTextFileMode(dialog.FileName, null);
            }
        };
        _stopText.Click += (_, _) => App.StopTextFileMode();

        App.GameActivity += OnGameActivity;
    }

    private void OnGameActivity()
    {
        if (!IsDisposed)
        {
            LoadValues();
        }
    }

    protected override void LoadValues()
    {
        var settings = App.Settings;
        _udpEnabled.Checked = settings.UdpEnabled;
        _port.Value = Math.Clamp(settings.UdpPort, (int)_port.Minimum, (int)_port.Maximum);
        _dsxFiles.Checked = settings.DsxCompatibilityFiles;

        var udp = App.Udp;
        if (!settings.UdpEnabled)
        {
            _udpStatus.Text = "Desligado.";
            _udpStatus.ForeColor = Theme.SubText;
        }
        else if (udp.IsRunning)
        {
            string last = udp.LastPacketAt is { } t ? $" Último comando às {t:HH:mm:ss}." : " Nenhum comando recebido ainda.";
            _udpStatus.Text = $"Ouvindo em 127.0.0.1:{udp.Port}.{last}";
            _udpStatus.ForeColor = Theme.Good;
        }
        else
        {
            _udpStatus.Text = udp.Error ?? "Não foi possível abrir a porta.";
            _udpStatus.ForeColor = Theme.Bad;
        }

        var textFile = App.TextFile;
        _stopText.Visible = textFile is not null;
        _textStatus.Text = textFile is null
            ? "Nenhum arquivo em uso."
            : $"Lendo {textFile.FilePath} ({textFile.GameName})" + (textFile.LastUpdateAt is { } u ? $" · atualizado às {u:HH:mm:ss}" : string.Empty);
        _textStatus.ForeColor = textFile is null ? Theme.SubText : Theme.Good;

        _gameStatus.Text = App.GameHasControl
            ? "Um jogo está controlando gatilhos ou luzes."
            : "Usando as configurações do seu perfil.";
        _gameStatus.ForeColor = App.GameHasControl ? Theme.Accent : Theme.Text;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            App.GameActivity -= OnGameActivity;
        }

        base.Dispose(disposing);
    }
}
