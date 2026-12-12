using DualDsense.App.Devices;
using DualDsense.App.UI.Controls;
using DualDsense.Core.Emulation;
using DualDsense.Core.Protocol;

namespace DualDsense.App.UI.Pages;

/// <summary>Página inicial: estado do controle, teste ao vivo e ações rápidas.</summary>
internal sealed class ControllerPage : Page
{
    private readonly Label _name;
    private readonly Label _details;
    private readonly Label _battery;
    private readonly ControllerView _view;
    private readonly Button _rumbleLeft;
    private readonly Button _rumbleRight;
    private readonly Button _disconnect;
    private readonly Label _emulation;

    public ControllerPage(AppController app)
        : base(app, "Controle")
    {
        var status = AddCard();
        _name = status.Add(Theme.Label("Nenhum controle conectado", Theme.Heading));
        _details = status.Add(Theme.Label(string.Empty, Theme.Small, Theme.SubText));
        _battery = status.Add(Theme.Label(string.Empty, Theme.BodyBold));
        _emulation = status.Add(Theme.Label(string.Empty, Theme.Small, Theme.SubText));

        var live = AddCard("Teste ao vivo", "Aperte os botões e mexa os analógicos para conferir se tudo responde.");
        _view = live.Add(new ControllerView { Width = live.ContentWidth, Height = 250 });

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

        if (c is null)
        {
            _name.Text = "Nenhum controle conectado";
            _details.Text = "Ligue o DualSense pelo cabo USB ou pareie pelo Bluetooth do Windows. Ele aparece aqui sozinho.";
            _battery.Text = string.Empty;
            _emulation.Text = string.Empty;
            return;
        }

        var d = c.Device;
        string connection = d.Connection == ConnectionType.Usb ? "USB" : "Bluetooth";
        string firmware = d.FirmwareVersion is null ? string.Empty : $" · firmware {d.FirmwareVersion}";
        string more = controllers.Count > 1 ? $" · {controllers.Count} controles conectados" : string.Empty;
        _name.Text = d.ProductName;
        _details.Text = $"Conectado por {connection}{firmware}{more}";

        var state = d.State;
        _battery.Text = state.BatteryPercent < 0
            ? "Bateria: lendo…"
            : $"Bateria: {state.BatteryPercent}%{BatterySuffix(state.BatteryStatus)}";
        _battery.ForeColor = Theme.BatteryColor(state.BatteryPercent);

        _emulation.Text = c.ActiveEmulation switch
        {
            EmulationMode.Xbox360 => "Os jogos veem um controle Xbox 360.",
            EmulationMode.DualShock4 => "Os jogos veem um DualShock 4.",
            _ when App.ActiveProfile.Emulation != EmulationMode.None && !App.ViGEm.IsAvailable =>
                "Emulação indisponível: instale o ViGEmBus (veja a página Emulação).",
            _ => "Emulação desligada: os jogos veem o DualSense original.",
        };
    }

    private static string BatterySuffix(BatteryStatus status) => status switch
    {
        BatteryStatus.Charging => " · carregando",
        BatteryStatus.Full => " · carga completa",
        _ => string.Empty,
    };

    public override void Tick()
    {
        var c = App.PrimaryController;
        _view.Update(c?.Device.State ?? ControllerState.Neutral, c is not null);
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
