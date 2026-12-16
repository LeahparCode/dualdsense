using DualDsense.Core.Emulation;
using DualDsense.Core.Protocol;

namespace DualDsense.App.UI;

/// <summary>
/// O app vive na bandeja. A janela principal é criada sob demanda e destruída ao fechar.
/// </summary>
internal sealed class TrayContext : ApplicationContext
{
    private readonly AppController _app;
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _profilesMenu;
    private readonly ToolStripMenuItem _emulationMenu;
    private readonly ToolStripMenuItem _disconnectItem;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _updateItem;
    private bool _balloonIsUpdate;
    private MainForm? _form;
    private Icon? _currentIcon;
    private string _iconKey = string.Empty;
    private DualDsense.Core.Settings.AppTheme _theme;

    public TrayContext(AppController app, bool showWindow)
    {
        _app = app;

        _menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowCheckMargin = true, ShowImageMargin = false };
        _statusItem = new ToolStripMenuItem("Sem controle") { Enabled = false };
        _profilesMenu = new ToolStripMenuItem("Perfil");
        _emulationMenu = new ToolStripMenuItem("Emulação");
        _disconnectItem = new ToolStripMenuItem("Desligar controle (Bluetooth)", null, (_, _) => DisconnectPrimary());
        _updateItem = new ToolStripMenuItem("Atualizar o DualDsense", null, (_, _) => InstallUpdate()) { Visible = false, Font = Theme.BodyBold };
        _menu.Items.Add(new ToolStripMenuItem("Abrir o DualDsense", null, (_, _) => ShowWindow()) { Font = Theme.BodyBold });
        _menu.Items.Add(_statusItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_profilesMenu);
        _menu.Items.Add(_emulationMenu);
        _menu.Items.Add(_disconnectItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(_updateItem);
        _menu.Items.Add(new ToolStripMenuItem("Sair", null, (_, _) => ExitThread()));
        _menu.Opening += (_, _) => RebuildMenus();

        _tray = new NotifyIcon
        {
            Text = "DualDsense",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowWindow();
            }
        };

        _theme = app.Settings.Theme;
        _app.ControllersChanged += UpdateTray;
        _app.SettingsChanged += UpdateTray;
        _app.SettingsChanged += OnThemeMaybeChanged;
        _app.ControllerConnected += session => Toast(ToastMessages.Connected(session));
        _app.ControllerDisconnected += (productName, slot) => Toast(ToastMessages.Disconnected(productName, slot));
        _app.ControllerCharging += session => Toast(ToastMessages.Charging(session));
        _app.ControllerLowBattery += session =>
        {
            if (_app.Settings.ShowConnectToast)
            {
                ConnectToast.Present(ToastMessages.LowBattery(session));
            }
            else
            {
                // Com os avisos desligados, bateria fraca ainda merece um alerta discreto do Windows.
                _tray.ShowBalloonTip(4000, "Bateria fraca", $"O {session.Device.ProductName} está com {session.Device.State.BatteryPercent}% de bateria.", ToolTipIcon.Warning);
            }
        };
        _app.Notification += (title, text) =>
        {
            _balloonIsUpdate = false;
            _tray.BalloonTipTitle = title;
            _tray.BalloonTipText = string.IsNullOrEmpty(text) ? title : text;
            _tray.ShowBalloonTip(3000);
        };
        _app.UpdateAvailable += release =>
        {
            _balloonIsUpdate = true;
            _tray.ShowBalloonTip(8000, "Atualização disponível",
                $"A versão v{release.Version.ToString(3)} do DualDsense está pronta. Clique aqui para atualizar.", ToolTipIcon.Info);
        };
        _tray.BalloonTipClicked += (_, _) =>
        {
            if (_balloonIsUpdate)
            {
                InstallUpdate();
            }
        };
        _app.Updates.Changed += () =>
        {
            var release = _app.Updates.Release;
            _updateItem.Visible = release is not null && _app.Updates.State is Updates.UpdateState.Available or Updates.UpdateState.Failed;
            _updateItem.Text = release is null ? "Atualizar o DualDsense" : $"Atualizar para a v{release.Version.ToString(3)}";
        };

        UpdateTray();
        if (showWindow)
        {
            ShowWindow();
        }
    }

    /// <summary>Abre as Configurações (onde aparece o progresso) e instala a versão nova.</summary>
    private void InstallUpdate()
    {
        ShowWindow();
        _form?.ShowPage(UI.MainForm.SettingsPageIndex);
        _ = _app.Updates.InstallAsync();
    }

    public void ShowWindow()
    {
        if (_form is null || _form.IsDisposed)
        {
            _form = new MainForm(_app);
            _form.FormClosing += OnFormClosing;
            _form.FormClosed += (sender, _) =>
            {
                // Só esquece a janela se for a atual (na troca de tema a antiga fecha depois da nova abrir).
                if (ReferenceEquals(_form, sender))
                {
                    _form = null;
                }

                // Devolve ao Windows a memória que a janela usou.
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false, compacting: true);
            };
        }

        _form.Show();
        if (_form.WindowState == FormWindowState.Minimized)
        {
            _form.WindowState = FormWindowState.Normal;
        }

        _form.Activate();
    }

    /// <summary>Recria a janela com as cores do tema novo, no mesmo lugar e na mesma seção.</summary>
    private void OnThemeMaybeChanged()
    {
        if (_app.Settings.Theme == _theme)
        {
            return;
        }

        _theme = _app.Settings.Theme;
        Program.ApplyTheme(_theme);
        if (_form is null || _form.IsDisposed || !_form.Visible)
        {
            return;
        }

        var old = _form;
        var bounds = old.WindowState == FormWindowState.Normal ? old.Bounds : old.RestoreBounds;
        var state = old.WindowState;
        int page = old.CurrentPage;
        old.FormClosing -= OnFormClosing;

        _form = null;
        ShowWindow();
        _form!.StartPosition = FormStartPosition.Manual;
        _form.Bounds = bounds;
        _form.WindowState = state;
        _form.ShowPage(page);
        old.Close();
    }

    private void Toast(ToastContent content)
    {
        if (_app.Settings.ShowConnectToast)
        {
            ConnectToast.Present(content);
        }
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !_app.Settings.CloseToTray)
        {
            ExitThread();
        }
    }

    private void UpdateTray()
    {
        var controllers = _app.Controllers;
        var c = controllers.Count > 0 ? controllers[0] : null;
        var state = c?.Device.State ?? ControllerState.Neutral;
        bool charging = state.BatteryStatus == BatteryStatus.Charging;

        string key = $"{c is not null}|{state.BatteryPercent / 5}|{charging}";
        if (key != _iconKey)
        {
            _iconKey = key;
            var old = _currentIcon;
            _currentIcon = IconFactory.CreateTrayIcon(c is not null, state.BatteryPercent, charging);
            _tray.Icon = _currentIcon;
            IconFactory.Destroy(old);
        }

        string text;
        if (c is null)
        {
            text = "DualDsense — sem controle";
        }
        else
        {
            string connection = c.Device.Connection == ConnectionType.Usb ? "USB" : "Bluetooth";
            string battery = state.BatteryPercent < 0 ? string.Empty : $" · {state.BatteryPercent}%" + (charging ? " carregando" : string.Empty);
            text = $"DualDsense — {c.Device.ProductName} ({connection}){battery}";
        }

        // O Windows limita o texto da bandeja a 127 caracteres.
        _tray.Text = text.Length > 127 ? text[..127] : text;
        _statusItem.Text = c is null ? "Sem controle conectado" : text.Replace("DualDsense — ", string.Empty, StringComparison.Ordinal);
    }

    private void RebuildMenus()
    {
        UpdateTray();

        _profilesMenu.DropDownItems.Clear();
        foreach (var profile in _app.Settings.Profiles)
        {
            string name = profile.Name;
            var item = new ToolStripMenuItem(name, null, (_, _) => _app.SwitchProfile(name)) { Checked = name == _app.Settings.ActiveProfile };
            _profilesMenu.DropDownItems.Add(item);
        }

        _emulationMenu.DropDownItems.Clear();
        AddEmulation("Xbox 360", EmulationMode.Xbox360);
        AddEmulation("DualShock 4", EmulationMode.DualShock4);
        AddEmulation("Desligada", EmulationMode.None);

        var primary = _app.PrimaryController;
        _disconnectItem.Visible = primary?.Device.Connection == ConnectionType.Bluetooth;

        foreach (var dropDown in new[] { _profilesMenu.DropDown, _emulationMenu.DropDown })
        {
            dropDown.Renderer = _menu.Renderer;
            if (dropDown is ToolStripDropDownMenu menu)
            {
                menu.ShowImageMargin = false;
                menu.ShowCheckMargin = true;
            }
        }
    }

    private void AddEmulation(string text, EmulationMode mode)
    {
        var item = new ToolStripMenuItem(text, null, (_, _) => _app.UpdateActiveProfile(p => p with { Emulation = mode }))
        {
            Checked = _app.ActiveProfile.Emulation == mode,
        };
        _emulationMenu.DropDownItems.Add(item);
    }

    private void DisconnectPrimary()
    {
        if (_app.PrimaryController is { } c && !_app.DisconnectBluetooth(c))
        {
            _tray.ShowBalloonTip(3000, "DualDsense", "Não foi possível desligar o controle.", ToolTipIcon.Warning);
        }
    }

    protected override void ExitThreadCore()
    {
        _app.ControllersChanged -= UpdateTray;
        _app.SettingsChanged -= UpdateTray;
        _app.SettingsChanged -= OnThemeMaybeChanged;
        if (_form is not null && !_form.IsDisposed)
        {
            _form.FormClosing -= OnFormClosing;
            _form.Close();
        }

        _tray.Visible = false;
        _tray.Dispose();
        _menu.Dispose();
        IconFactory.Destroy(_currentIcon);
        base.ExitThreadCore();
    }
}
