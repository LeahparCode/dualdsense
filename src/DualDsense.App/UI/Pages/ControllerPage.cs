using DualDsense.App.Devices;
using DualDsense.App.UI.Controls;
using DualDsense.Core.Control;
using DualDsense.Core.Emulation;
using DualDsense.Core.Protocol;

namespace DualDsense.App.UI.Pages;

/// <summary>Página inicial: estado do controle, teste ao vivo e ações rápidas.</summary>
internal sealed class ControllerPage : Page
{
    private readonly Label _name;
    private readonly Label _details;
    private static ControllerModel _model = ControllerModel.DualSense;

    private readonly BatteryIndicator _battery;
    private readonly ControllerPhoto _view;
    private readonly ComboBox _modelCombo;
    private ControllerKind? _lastKind;
    private readonly Button _rumbleLeft;
    private readonly Button _rumbleRight;
    private readonly Button _disconnect;
    private readonly Label _emulation;
    private readonly Card _help;
    private readonly Label _helpTitle;
    private readonly Label _helpAdvice;
    private readonly Button _allowHidHide;
    private readonly Button _restart;
    private readonly Button _bluetooth;

    public ControllerPage(AppController app)
        : base(app, "Controle", "Estado, bateria e teste ao vivo dos botões")
    {
        var status = AddCard();
        _name = status.Add(Theme.Label("Nenhum controle conectado", Theme.Heading));
        _details = status.Add(Theme.Label(string.Empty, Theme.Small, Theme.SubText));
        _battery = status.Add(new BatteryIndicator());
        _emulation = status.Add(Theme.Label(string.Empty, Theme.Small, Theme.SubText));

        // Ajuda quando nenhum controle aparece: diz a causa provável e oferece a correção.
        _help = AddCard();
        _helpTitle = _help.Add(Theme.Label(string.Empty, Theme.BodyBold, Theme.Warn));
        _helpAdvice = _help.Add(Theme.Paragraph(string.Empty, _help.ContentWidth, Theme.Text));
        var rescan = Theme.Button("Procurar de novo", primary: true);
        _allowHidHide = Theme.Button("Liberar o DualDsense no HidHide");
        _restart = Theme.Button("Reiniciar o DualDsense");
        _bluetooth = Theme.Button("Abrir Bluetooth do Windows");
        _bluetooth.Click += (_, _) =>
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });
        var copy = Theme.Button("Copiar diagnóstico");
        _help.AddRow(rescan, _bluetooth, _allowHidHide, _restart, copy);
        _restart.Click += (_, _) => Program.Restart();
        rescan.Click += (_, _) =>
        {
            App.RescanControllers();
            _helpTitle.Text = "Procurando…";
        };
        _allowHidHide.Click += (_, _) =>
        {
            if (App.AllowInHidHide())
            {
                _helpTitle.Text = "Liberado no HidHide. Procurando o controle…";
                _helpAdvice.Text = "Se ele não aparecer em alguns segundos, clique em \"Reiniciar o DualDsense\": " +
                                   "o HidHide às vezes só vale depois que o programa é reaberto.";
                _restart.Visible = true;
            }
            else
            {
                MessageBox.Show(this,
                    "Não foi possível liberar no HidHide (a permissão de administrador foi negada ou o HidHide não respondeu).\n\n" +
                    "Você pode fazer isso à mão: abra o \"HidHide Configuration Client\", desmarque o controle na aba Devices " +
                    "e adicione o DualDsense.exe na aba Applications.",
                    "DualDsense", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        copy.Click += (_, _) =>
        {
            Clipboard.SetText(App.BuildDiagnosticsReport());
            MessageBox.Show(this, "Diagnóstico copiado. Cole onde quiser pedir ajuda (Ctrl+V).", "DualDsense",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        var live = AddCard("Teste ao vivo", "Aperte os botões e mexa os analógicos para conferir se tudo responde.");
        var modelLabel = Theme.Label("Visual:", Theme.Small, Theme.SubText);
        modelLabel.Margin = new Padding(0, 8, 6, 0);
        var model = _modelCombo = Theme.Combo(160);
        model.AccessibleName = "Modelo da foto";
        model.Items.AddRange(["DualSense", "DualShock 4"]);
        model.SelectedIndex = (int)_model;
        live.AddRow(modelLabel, model);
        _view = live.Add(new ControllerPhoto { Width = live.ContentWidth, Height = 540, Model = _model });
        model.SelectedIndexChanged += (_, _) =>
        {
            _model = (ControllerModel)model.SelectedIndex;
            _view.Model = _model;
        };

        _rumbleLeft = Theme.Button("Vibrar motor esquerdo");
        _rumbleRight = Theme.Button("Vibrar motor direito");
        _disconnect = Theme.Button("Desligar controle (Bluetooth)");
        live.AddRow(_rumbleLeft, _rumbleRight, _disconnect);

        _rumbleLeft.Click += (_, _) => WithController(c => App.TestRumble(c, left: true, right: false));
        _rumbleRight.Click += (_, _) => WithController(c => App.TestRumble(c, left: false, right: true));
        _disconnect.Click += (_, _) => WithController(c =>
        {
            if (!App.DisconnectBluetooth(c))
            {
                MessageBox.Show(this, "Não foi possível desligar o controle pelo Bluetooth.", "DualDsense",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        });

        App.ControllersChanged += OnControllersChanged;
    }

    private void WithController(Action<ControllerSession> action)
    {
        if (App.PrimaryController is { } c)
        {
            action(c);
        }
    }

    private void OnControllersChanged()
    {
        if (!IsDisposed)
        {
            LoadValues();
        }
    }

    protected override void LoadValues()
    {
        var controllers = App.Controllers;
        var c = controllers.Count > 0 ? controllers[0] : null;
        bool connected = c is not null;

        _rumbleLeft.Enabled = connected;
        _rumbleRight.Enabled = connected;
        _disconnect.Visible = c?.Device.Connection == ConnectionType.Bluetooth;

        _help.Visible = c is null;
        if (c is null)
        {
            _name.Text = "Nenhum controle conectado";
            _details.Text = "Ligue o DualSense ou o DualShock 4 pelo cabo USB, ou pareie pelo Bluetooth do Windows. Ele aparece aqui sozinho.";
            _battery.Visible = false;
            _emulation.Text = string.Empty;

            var diagnosis = App.DiagnoseControllers();
            _helpTitle.Text = diagnosis.Title;
            _helpAdvice.Text = diagnosis.Advice;
            bool blocked = diagnosis.Cause == MissingControllerCause.HiddenOrBlocked;
            _allowHidHide.Visible = blocked && Platform.HidHide.IsInstalled;
            _restart.Visible = blocked;
            _bluetooth.Visible = diagnosis.Cause is MissingControllerCause.PairedNotConnected or
                MissingControllerCause.NotConnected or MissingControllerCause.DriverProblem;
            return;
        }

        var d = c.Device;

        // A foto acompanha o controle conectado (dá para trocar à mão depois).
        if (_lastKind != d.Kind)
        {
            _lastKind = d.Kind;
            _modelCombo.SelectedIndex = d.Kind == ControllerKind.DualShock4 ? 1 : 0;
        }

        string connection = d.Connection == ConnectionType.Usb ? "USB" : "Bluetooth";
        string firmware = d.FirmwareVersion is null ? string.Empty : $" · firmware {d.FirmwareVersion}";
        string more = controllers.Count > 1 ? $" · {controllers.Count} controles conectados" : string.Empty;
        _name.Text = d.ProductName;
        _details.Text = $"Conectado por {connection}{firmware}{more}";

        var state = d.State;
        _battery.Visible = true;
        _battery.SetLevel(state.BatteryPercent, state.BatteryStatus);

        _emulation.Text = c.ActiveEmulation switch
        {
            EmulationMode.Xbox360 => "Os jogos veem um controle Xbox 360.",
            EmulationMode.DualShock4 => "Os jogos veem um DualShock 4.",
            _ when App.ActiveProfile.Emulation != EmulationMode.None && !App.ViGEm.IsAvailable =>
                "Emulação indisponível: instale o ViGEmBus (veja a página Emulação).",
            _ => $"Emulação desligada: os jogos veem o {d.ProductName} original.",
        };
    }

    public override void Tick()
    {
        var c = App.PrimaryController;
        if (c is null)
        {
            _view.Update(ControllerState.Neutral, false, Theme.Accent, PlayerLedPatterns.Player1);
            return;
        }

        // A mesma saída que vai para o controle: a barra de luz do desenho acompanha efeitos e jogos.
        var output = c.Composer.Compose();
        _view.Update(c.Device.State, true, Color.FromArgb(output.LightRed, output.LightGreen, output.LightBlue), output.PlayerLeds);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            App.ControllersChanged -= OnControllersChanged;
        }

        base.Dispose(disposing);
    }
}
