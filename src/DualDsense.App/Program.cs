using DualDsense.App.UI;
using DualDsense.Core.Settings;

namespace DualDsense.App;

internal static class Program
{
    private const string MutexName = @"Local\DualDsense.SingleInstance";
    private const string ShowEventName = @"Local\DualDsense.Show";

    /// <summary>
    /// Argumentos aceitos (os dois primeiros iguais aos do DualSenseX, para os .bat de jogos funcionarem):
    ///   --GameName NOME           nome do jogo (modo arquivo de texto)
    ///   --FileLocation "arquivo"  arquivo de gatilhos que o jogo escreve
    ///   --minimized               abre só na bandeja
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        var options = CommandLine.Parse(args);

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            // Já está aberto: entrega os argumentos (se houver) e pede para mostrar a janela.
            if (options.FileLocation is not null)
            {
                CommandLine.WritePending(options);
            }

            try
            {
                using var show = EventWaitHandle.OpenExisting(ShowEventName);
                show.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
            }

            return 0;
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#pragma warning disable WFO5001 // Modo escuro nativo do WinForms (barras de rolagem, listas, diálogos).
        Application.SetColorMode(SystemColorMode.Dark);
#pragma warning restore WFO5001
        Application.ThreadException += (_, e) => ReportCrash(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ReportCrash(e.ExceptionObject as Exception);

        // Garante um contexto de sincronização antes de criar o controlador.
        using var syncControl = new Control();
        _ = syncControl.Handle;
        var ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();

        AppController app;
        try
        {
            app = new AppController(ui, SettingsStore.CreateDefault());
            app.Start();
        }
        catch (Exception ex)
        {
            ReportCrash(ex);
            MessageBox.Show(
                $"O DualDsense não conseguiu iniciar.\n\n{ex.Message}\n\nOs detalhes foram salvos em {Path.Combine(SettingsStore.DefaultDirectory, "erros.log")}.",
                "DualDsense", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }

        using var appScope = app;

        if (options.FileLocation is not null)
        {
            app.StartTextFileMode(options.FileLocation, options.GameName);
        }

        bool showWindow = !options.Minimized && !app.Settings.StartMinimized && options.FileLocation is null;
        using var context = new TrayContext(app, showWindow);

        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var registration = ThreadPool.RegisterWaitForSingleObject(showEvent, (_, _) =>
        {
            ui.Post(_ =>
            {
                if (CommandLine.TakePending() is { FileLocation: { } file } pending)
                {
                    app.StartTextFileMode(file, pending.GameName);
                }
                else
                {
                    context.ShowWindow();
                }
            }, null);
        }, null, Timeout.Infinite, executeOnlyOnce: false);

        Application.Run(context);
        registration.Unregister(null);
        return 0;
    }

    private static void ReportCrash(Exception? ex)
    {
        if (ex is null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(SettingsStore.DefaultDirectory);
            File.AppendAllText(Path.Combine(SettingsStore.DefaultDirectory, "erros.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
    }
}
