using DualDsense.App.UI.Controls;
using DualDsense.App.UI.Pages;
using DualDsense.Core.Protocol;
using DualDsense.Core.Settings;

namespace DualDsense.App.UI;

/// <summary>
/// Janela principal. É criada só quando o usuário abre e destruída ao fechar (o app segue na bandeja),
/// então não ocupa memória nem CPU enquanto você joga.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly AppController _app;
    private readonly Panel _content;
    private readonly Label _pageTitle;
    private readonly Label _pageSubtitle;
    private readonly ComboBox _profiles;
    private readonly Label _sidebarStatus;
    private readonly Label _sidebarBattery;
    private readonly BatteryIndicator _sidebarBatteryIcon;
    private int _pageIndex;
    private readonly List<(NavButton Button, Func<Page> Factory)> _nav = [];
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 33 };
    private Page? _page;
    private bool _loadingProfiles;

    public MainForm(AppController app)
    {
        _app = app;
        Text = "DualDsense";
        Icon = IconFactory.AppIcon;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(900, 640);
        MinimumSize = new Size(820, 600);
        KeyPreview = true;

        // ----- Barra lateral -----
        var sidebar = new SidebarPanel { Dock = DockStyle.Left, Width = 200, BackColor = Theme.Sidebar, Padding = new Padding(12, 18, 12, 14) };
        var logo = new PictureBox
        {
            Image = new Icon(IconFactory.AppIcon, 32, 32).ToBitmap(),
            SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(30, 30),
            Location = new Point(18, 20),
            BackColor = Color.Transparent,
            AccessibleRole = AccessibleRole.Graphic,
            AccessibleName = "Ícone do DualDsense",
        };
        var brand = Theme.Label("DualDsense", Theme.Brand);
        brand.Location = new Point(54, 20);
        var tagline = Theme.Label("DualSense e DualShock 4 no PC", Theme.Small, Theme.SubText);
        tagline.Location = new Point(19, 58);

        var navStack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Location = new Point(12, 90),
            Size = new Size(180, 330),
            BackColor = Theme.Sidebar,
            AccessibleRole = AccessibleRole.PageTabList,
            AccessibleName = "Seções",
        };

        AddNav(navStack, "Controle", Glyph.Controller, () => new ControllerPage(_app));
        AddNav(navStack, "Gatilhos", Glyph.Triggers, () => new TriggersPage(_app));
        AddNav(navStack, "Luzes", Glyph.Lights, () => new LightsPage(_app));
        AddNav(navStack, "Vibração", Glyph.Vibration, () => new VibrationPage(_app));
        AddNav(navStack, "Emulação", Glyph.Emulation, () => new EmulationPage(_app));
        AddNav(navStack, "Jogos e mods", Glyph.Games, () => new GamesPage(_app));
        AddNav(navStack, "Configurações", Glyph.Settings, () => new SettingsPage(_app));

        // Cartão do controle no pé da barra lateral.
        var statusCard = new Card(width: 176)
        {
            BackColor = Theme.Sidebar,
            Padding = new Padding(12, 10, 12, 10),
            Margin = new Padding(0, 0, 0, 10),
        };
        statusCard.Body.MinimumSize = statusCard.Body.MaximumSize = new Size(176 - 24, 0);
        statusCard.Body.Location = new Point(12, 10);
        _sidebarStatus = Theme.Label(string.Empty, Theme.Small, Theme.SubText);
        _sidebarStatus.MaximumSize = new Size(150, 0);
        _sidebarBattery = Theme.Label(string.Empty, Theme.BodyBold);
        _sidebarBattery.MaximumSize = new Size(150, 0);
        _sidebarBatteryIcon = new BatteryIndicator(compact: true) { Width = 150, Visible = false };
        statusCard.Add(_sidebarBattery);
        statusCard.Add(_sidebarStatus);
        statusCard.Add(_sidebarBatteryIcon);

        // Troca de tema (claro/escuro): a janela é recriada com as cores novas.
        var themeButton = (PillButton)Theme.Button(Theme.IsDark ? "Tema claro" : "Tema escuro");
        themeButton.Glyph = Theme.IsDark ? Glyph.Sun : Glyph.Moon;
        themeButton.AccessibleName = Theme.IsDark ? "Mudar para o tema claro" : "Mudar para o tema escuro";
        themeButton.AutoSize = false;
        themeButton.Size = new Size(176, 34);
        themeButton.Margin = new Padding(0, 0, 0, 12);
        themeButton.Click += (_, _) => ToggleTheme();

        var statusBox = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Theme.Sidebar,
            Padding = new Padding(0, 0, 0, 0),
        };
        statusBox.Controls.Add(statusCard);
        statusBox.Controls.Add(themeButton);

        sidebar.Controls.Add(statusBox);
        sidebar.Controls.Add(navStack);
        sidebar.Controls.Add(tagline);
        sidebar.Controls.Add(brand);
        sidebar.Controls.Add(logo);

        // ----- Cabeçalho com perfil -----
        var header = new Panel { Dock = DockStyle.Top, Height = 88, BackColor = Theme.Background, Padding = new Padding(28, 20, 20, 0) };
        _pageTitle = Theme.Label(string.Empty, Theme.Title);
        _pageTitle.Location = new Point(26, 16);
        _pageSubtitle = Theme.Label(string.Empty, Theme.Small, Theme.SubText);
        _pageSubtitle.Location = new Point(29, 56);

        var profileBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Background,
            Padding = new Padding(0, 6, 0, 0),
        };
        var profileLabel = Theme.Label("Perfil", Theme.Small, Theme.SubText);
        profileLabel.Margin = new Padding(0, 10, 8, 0);
        _profiles = Theme.Combo(170);
        _profiles.AccessibleName = "Perfil ativo";
        var newProfile = Theme.Button("+");
        newProfile.AccessibleName = "Novo perfil";
        var profileMenuButton = Theme.Button("⋯");
        profileMenuButton.AccessibleName = "Mais opções de perfil";
        foreach (var small in new[] { newProfile, profileMenuButton })
        {
            // Botões quadrados da mesma altura da lista de perfis.
            small.AutoSize = false;
            small.Padding = Padding.Empty;
            small.Size = new Size(_profiles.Height + 6, _profiles.Height + 6);
            small.Margin = new Padding(0, 1, 6, 0);
        }

        _profiles.Margin = new Padding(0, 4, 8, 0);
        profileBar.Controls.AddRange([profileLabel, _profiles, newProfile, profileMenuButton]);
        header.Controls.Add(profileBar);
        header.Controls.Add(_pageTitle);
        header.Controls.Add(_pageSubtitle);

        var tips = new ToolTip();
        tips.SetToolTip(newProfile, "Novo perfil (cópia do atual)");
        tips.SetToolTip(profileMenuButton, "Renomear ou excluir o perfil");
        tips.SetToolTip(themeButton, "Trocar o tema (Ctrl+T)");

        var profileMenu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false };
        profileMenu.Items.Add("Renomear perfil…", null, (_, _) => RenameProfile());
        profileMenu.Items.Add("Excluir perfil", null, (_, _) => DeleteProfile());
        profileMenuButton.Click += (_, _) => profileMenu.Show(profileMenuButton, new Point(0, profileMenuButton.Height));
        newProfile.Click += (_, _) => NewProfile();
        _profiles.SelectedIndexChanged += (_, _) =>
        {
            if (!_loadingProfiles && _profiles.SelectedItem is string name)
            {
                _app.SwitchProfile(name);
            }
        };

        _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Background };

        // Versão, discreta, no canto inferior direito.
        var footer = new Panel { Dock = DockStyle.Bottom, Height = 22, BackColor = Theme.Background };
        string version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? string.Empty;
        var versionLabel = Theme.Label($"v{version}", Theme.Small, Theme.SubText);
        versionLabel.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        versionLabel.AccessibleName = $"Versão {version}";
        footer.Controls.Add(versionLabel);
        footer.Layout += (_, _) => versionLabel.Location = new Point(footer.Width - versionLabel.Width - 14, footer.Height - versionLabel.Height - 4);

        Controls.Add(_content);
        Controls.Add(footer);
        Controls.Add(header);
        Controls.Add(sidebar);

        _app.SettingsChanged += LoadProfiles;
        _app.ControllersChanged += UpdateSidebarStatus;
        _tick.Tick += (_, _) => _page?.Tick();

        LoadProfiles();
        UpdateSidebarStatus();
        Navigate(0);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.UseDarkTitleBar(Handle);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        _tick.Enabled = Visible && WindowState != FormWindowState.Minimized;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _tick.Enabled = Visible && WindowState != FormWindowState.Minimized;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        // Ctrl+1..7 troca de seção; Ctrl+T troca o tema.
        if (e.Control && e.KeyCode is >= Keys.D1 and <= Keys.D7)
        {
            Navigate(e.KeyCode - Keys.D1);
            e.Handled = true;
        }
        else if (e.Control && e.KeyCode == Keys.T)
        {
            e.Handled = true;
            ToggleTheme();
        }
    }

    private void AddNav(FlowLayoutPanel stack, string text, Glyph glyph, Func<Page> factory)
    {
        int index = _nav.Count;
        var button = new NavButton(text, glyph);
        button.Click += (_, _) => Navigate(index);
        _nav.Add((button, factory));
        stack.Controls.Add(button);
    }

    private void ToggleTheme() =>
        _app.UpdateSettings(s => s with { Theme = s.Theme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark });

    /// <summary>Posição da seção Configurações no menu.</summary>
    public const int SettingsPageIndex = 6;

    /// <summary>Seção aberta (para reabrir a mesma ao trocar de tema).</summary>
    public int CurrentPage => _pageIndex;

    public void ShowPage(int index) => Navigate(index);

    private void Navigate(int index)
    {
        if (index < 0 || index >= _nav.Count)
        {
            return;
        }

        _pageIndex = index;
        for (int i = 0; i < _nav.Count; i++)
        {
            _nav[i].Button.Selected = i == index;
        }

        // Só uma página existe por vez: as outras são criadas quando abertas.
        _content.SuspendLayout();
        var old = _page;
        _page = _nav[index].Factory();
        _content.Controls.Add(_page);
        if (old is not null)
        {
            _content.Controls.Remove(old);
            old.Dispose();
        }

        _content.ResumeLayout();
        _pageTitle.Text = _page.Title;
        _pageSubtitle.Text = _page.Subtitle;
        _page.Tick();

        // O foco fica no item do menu (como numa aba), e não no primeiro botão da página,
        // senão o WinForms rola a página e esconde o topo.
        ActiveControl = _nav[index].Button;
    }

    private void LoadProfiles()
    {
        _loadingProfiles = true;
        try
        {
            var names = _app.Settings.Profiles.Select(p => p.Name).ToArray();
            if (!names.SequenceEqual(_profiles.Items.Cast<string>()))
            {
                _profiles.Items.Clear();
                _profiles.Items.AddRange(names);
            }

            _profiles.SelectedItem = _app.Settings.ActiveProfile;
        }
        finally
        {
            _loadingProfiles = false;
        }
    }

    private void UpdateSidebarStatus()
    {
        var controllers = _app.Controllers;
        if (controllers.Count == 0)
        {
            _sidebarBattery.Text = "Sem controle";
            _sidebarBattery.ForeColor = Theme.SubText;
            _sidebarStatus.Text = "Conecte por cabo ou Bluetooth";
            _sidebarBatteryIcon.Visible = false;
            return;
        }

        var c = controllers[0];
        var state = c.Device.State;
        _sidebarBatteryIcon.Visible = true;
        _sidebarBatteryIcon.SetLevel(state.BatteryPercent, state.BatteryStatus);
        _sidebarBattery.Text = c.Device.ProductName;
        _sidebarBattery.ForeColor = Theme.Text;
        _sidebarStatus.Text = $"Controle {c.PlayerSlot} · " + (c.Device.Connection == ConnectionType.Usb ? "USB" : "Bluetooth") +
                              (controllers.Count > 1 ? $" · +{controllers.Count - 1}" : string.Empty);
    }

    private void NewProfile()
    {
        string? name = Prompt.Show(this, "Novo perfil", "Nome do perfil (começa como cópia do atual):", "Novo perfil");
        if (name is not null)
        {
            _app.AddProfile(name);
        }
    }

    private void RenameProfile()
    {
        string? name = Prompt.Show(this, "Renomear perfil", "Novo nome:", _app.Settings.ActiveProfile);
        if (name is not null && !_app.RenameActiveProfile(name))
        {
            MessageBox.Show(this, "Esse nome está vazio ou já é usado por outro perfil.", "DualDsense", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void DeleteProfile()
    {
        if (_app.Settings.Profiles.Count <= 1)
        {
            MessageBox.Show(this, "É preciso ter pelo menos um perfil.", "DualDsense", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (MessageBox.Show(this, $"Excluir o perfil \"{_app.Settings.ActiveProfile}\"?", "DualDsense",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
        {
            _app.DeleteActiveProfile();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _app.SettingsChanged -= LoadProfiles;
            _app.ControllersChanged -= UpdateSidebarStatus;
            _tick.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>Barra lateral com uma linha fina separando-a do conteúdo.</summary>
internal sealed class SidebarPanel : Panel
{
    public SidebarPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Border);
        e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height);
    }
}
