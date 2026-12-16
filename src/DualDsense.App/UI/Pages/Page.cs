using DualDsense.App.UI.Controls;

namespace DualDsense.App.UI.Pages;

/// <summary>
/// Base das páginas: conteúdo empilhado com rolagem, e recarga a partir das configurações
/// quando elas mudam (sem disparar salvamentos em cadeia).
/// </summary>
internal abstract class Page : UserControl
{
    protected const int ContentWidth = 620;

    private readonly FlowLayoutPanel _stack;

    protected Page(AppController app, string title, string subtitle)
    {
        App = app;
        Title = title;
        Subtitle = subtitle;
        Dock = DockStyle.Fill;
        BackColor = Theme.Background;
        AutoScroll = true;
        Padding = new Padding(28, 8, 16, 24);

        _stack = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Background,
            Location = new Point(Padding.Left, Padding.Top),
            Margin = Padding.Empty,
        };
        Controls.Add(_stack);

        App.SettingsChanged += OnSettingsChanged;
    }

    protected AppController App { get; }

    public string Title { get; }

    /// <summary>Frase curta sob o título, dizendo para que serve a seção.</summary>
    public string Subtitle { get; }

    /// <summary>Verdadeiro enquanto os controles são preenchidos a partir das configurações.</summary>
    protected bool Loading { get; private set; }

    protected Card AddCard(string? title = null, string? description = null)
    {
        var card = new Card(title, description, ContentWidth);
        _stack.Controls.Add(card);
        return card;
    }

    protected void AddControl(Control control) => _stack.Controls.Add(control);

    /// <summary>Preenche os controles com os valores atuais.</summary>
    protected abstract void LoadValues();

    /// <summary>Chamado ~30x por segundo enquanto a página está visível. Use só para coisas ao vivo.</summary>
    public virtual void Tick()
    {
    }

    public void Reload()
    {
        Loading = true;
        try
        {
            LoadValues();
        }
        finally
        {
            Loading = false;
        }
    }

    /// <summary>
    /// O WinForms rola a página até o controle que recebe foco mesmo quando ele já está visível,
    /// escondendo o topo. Só rolamos quando o controle focado está fora da área visível (teclado).
    /// </summary>
    protected override Point ScrollToControl(Control activeControl)
    {
        var bounds = RectangleToClient(activeControl.RectangleToScreen(activeControl.ClientRectangle));
        return ClientRectangle.Contains(bounds) ? DisplayRectangle.Location : base.ScrollToControl(activeControl);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.ThemeScrollBars(this);
        Reload();
        // Toda seção abre do topo.
        BeginInvoke(() => AutoScrollPosition = Point.Empty);
    }

    private void OnSettingsChanged()
    {
        if (IsHandleCreated && !IsDisposed)
        {
            Reload();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            App.SettingsChanged -= OnSettingsChanged;
        }

        base.Dispose(disposing);
    }
}
