using System.Diagnostics;
using System.Reflection;
using DualDsense.App.UI;
using DualDsense.Core.Settings;

namespace DualDsense.App;

internal static class Program
{
    private const string MutexName = @"Local\DualDsense.SingleInstance";
    private const string ShowEventName = @"Local\DualDsense.Show";
    private const string QuitEventName = @"Local\DualDsense.Quit";

    private static Version CurrentVersion => Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0);

    private static string InstanceFile => Path.Combine(SettingsStore.DefaultDirectory, "instancia.txt");

    /// <summary>
    /// Argumentos aceitos (os dois primeiros são os que os .bat de jogos antigos usam):
    ///   --GameName NOME           nome do jogo (modo arquivo de texto)
    ///   --FileLocation "arquivo"  arquivo de gatilhos que o jogo escreve
    ///   --minimized               abre só na bandeja
    ///   --restart                 fecha a cópia que estiver aberta e assume o lugar dela
    ///   --exemplo-aviso           mostra os avisos de conectado e desconectado ao abrir (para ver como ficam)
    /// </summary>
    [STAThread]
    private static int Main(string[] args)
    {
        var options = CommandLine.Parse(args);

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool owned);
        if (!owned)
        {
            if (options.Restart || ShouldReplaceRunningInstance())
            {
                // Pede para a cópia aberta (mais antiga, ou de outra pasta) fechar e espera ela sair.
                // Versões até a 1.0.1 não atendem o pedido: nesse caso, encerramos o processo delas.
                if (!Signal(QuitEventName))
                {
                    CloseOldInstances();
                }

                owned = WaitForMutex(mutex, TimeSpan.FromSeconds(15));
            }

            if (!owned)
            {
                // Já está aberto: entrega os argumentos (se houver) e pede para mostrar a janela.
                if (options.FileLocation is not null)
                {
                    CommandLine.WritePending(options);
                }

                Signal(ShowEventName);
                return 0;
            }
        }

        try
        {
            WriteInstanceInfo();
            return Run(options);
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private static int Run(CommandLineOptions options)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        // O tema precisa valer antes da primeira janela existir.
        ApplyTheme(SettingsStore.CreateDefault().Load().Theme);
        DualDsense.App.Updates.Updater.CleanupAfterUpdate();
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

        bool showWindow = options.Restart ||
                          (!options.Minimized && !app.Settings.StartMinimized && options.FileLocation is null);
        using var context = new TrayContext(app, showWindow);
        if (options.DemoToast)
        {
            foreach (var example in ToastMessages.Examples("DualSense"))
            {
                ConnectToast.Present(example);
            }
        }

        using var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var showRegistration = ThreadPool.RegisterWaitForSingleObject(showEvent, (_, _) =>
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

        using var quitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEventName);
        var quitRegistration = ThreadPool.RegisterWaitForSingleObject(quitEvent, (_, _) =>
            ui.Post(_ => context.ExitThread(), null), null, Timeout.Infinite, executeOnlyOnce: true);

        Application.Run(context);
        showRegistration.Unregister(null);
        quitRegistration.Unregister(null);
        return 0;
    }

    /// <summary>Aplica o tema às cores do app e aos controles nativos do Windows (barras de rolagem, listas, diálogos).</summary>
    public static void ApplyTheme(AppTheme theme)
    {
        Theme.Apply(theme);
        try
        {
#pragma warning disable WFO5001 // Modo de cor nativo do WinForms ainda marcado como experimental.
            Application.SetColorMode(theme == AppTheme.Light ? SystemColorMode.Classic : SystemColorMode.Dark);
#pragma warning restore WFO5001
        }
        catch (InvalidOperationException)
        {
            // Com janelas já abertas o Windows pode recusar: as cores do app mudam do mesmo jeito.
        }
    }

    /// <summary>Abre uma cópia nova deste executável, que fecha a atual e assume o lugar dela.</summary>
    public static void Restart()
    {
        if (Environment.ProcessPath is { } exe)
        {
            Process.Start(new ProcessStartInfo(exe, "--restart") { UseShellExecute = false });
        }
    }

    /// <summary>
    /// Substitui a cópia aberta quando esta é mais nova, ou é a mesma versão mas em outra pasta
    /// (ex.: o arquivo foi movido para uma pasta fixa e a cópia antiga continua na bandeja).
    /// </summary>
    private static bool ShouldReplaceRunningInstance()
    {
        try
        {
            if (!File.Exists(InstanceFile))
            {
                // Só versões anteriores à 1.0.2 rodam sem gravar este arquivo.
                return true;
            }

            string[] lines = File.ReadAllLines(InstanceFile);
            if (lines.Length < 2 || !Version.TryParse(lines[0], out var runningVersion))
            {
                return false;
            }

            string runningPath = lines[1];
            int comparison = CurrentVersion.CompareTo(runningVersion);
            bool samePath = string.Equals(Path.GetFullPath(runningPath), Path.GetFullPath(Environment.ProcessPath ?? string.Empty),
                StringComparison.OrdinalIgnoreCase);
            return comparison > 0 || (comparison == 0 && !samePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private static void WriteInstanceInfo()
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.DefaultDirectory);
            File.WriteAllLines(InstanceFile, [CurrentVersion.ToString(), Environment.ProcessPath ?? string.Empty]);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static bool WaitForMutex(Mutex mutex, TimeSpan timeout)
    {
        try
        {
            return mutex.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            return true; // a outra cópia fechou sem liberar: o mutex agora é nosso
        }
    }

    private static bool Signal(string eventName)
    {
        try
        {
            using var handle = EventWaitHandle.OpenExisting(eventName);
            handle.Set();
            return true;
        }
        catch (WaitHandleCannotBeOpenedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Encerra cópias antigas do DualDsense que não sabem atender o pedido de fechar.
    /// Ignora processos que acabaram de abrir (dois cliques seguidos no atalho).
    /// </summary>
    private static void CloseOldInstances()
    {
        using var self = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName(self.ProcessName))
        {
            using (process)
            {
                try
                {
                    if (process.Id == self.Id || DateTime.Now - process.StartTime < TimeSpan.FromSeconds(3))
                    {
                        continue;
                    }

                    process.Kill();
                    process.WaitForExit(5000);
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    // Já fechou, ou é de outro usuário.
                }
            }
        }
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
