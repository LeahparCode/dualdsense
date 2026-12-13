using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace DualDsense.App.Platform;

/// <summary>
/// Integração opcional com o HidHide (Nefarius): esconde o DualSense real dos jogos para que
/// eles vejam só o controle virtual, evitando entradas em dobro. Usa o HidHideCLI, que pede
/// elevação (UAC) só no momento em que o usuário aplica.
/// </summary>
public static class HidHide
{
    private static readonly string[] CliCandidates =
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Nefarius Software Solutions", "HidHide", "x64", "HidHideCLI.exe"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Nefarius Software Solutions e.U", "HidHide", "x64", "HidHideCLI.exe"),
    ];

    public static string? CliPath => CliCandidates.FirstOrDefault(File.Exists);

    public static bool IsInstalled => CliPath is not null;

    /// <summary>
    /// Converte o caminho HID ("\\?\hid#vid_054c&amp;pid_0ce6#7&amp;...#{guid}") no ID de instância
    /// que o HidHide espera ("HID\VID_054C&amp;PID_0CE6\7&amp;...").
    /// </summary>
    public static string ToInstanceId(string devicePath)
    {
        string path = devicePath;
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            path = path[4..];
        }

        int guidStart = path.LastIndexOf("#{", StringComparison.Ordinal);
        if (guidStart > 0)
        {
            path = path[..guidStart];
        }

        return path.Replace('#', '\\').ToUpperInvariant();
    }

    /// <summary>
    /// Só coloca o DualDsense na lista de programas que enxergam controles escondidos (pede UAC).
    /// Resolve o caso de quem já usava o HidHide com outro programa de controle.
    /// </summary>
    public static bool AllowThisApp() => Unblock([], unhideDevices: false);

    /// <summary>
    /// Desbloqueia o controle para o DualDsense numa única permissão de administrador: registra o app
    /// na lista de permitidos e, se pedido, para de esconder os aparelhos dados (IDs de instância do
    /// Gerenciador de Dispositivos). Tirar o controle da lista vale na hora; a lista de apps às vezes
    /// só vale depois de reabrir o programa.
    /// </summary>
    public static bool Unblock(IEnumerable<string> instanceIds, bool unhideDevices)
    {
        var args = new StringBuilder($"--app-reg \"{Environment.ProcessPath}\"");
        if (unhideDevices)
        {
            foreach (string id in instanceIds)
            {
                args.Append(" --dev-unhide \"").Append(id).Append('"');
            }
        }

        return RunElevated(args.ToString());
    }

    /// <summary>
    /// Autoriza o DualDsense a continuar vendo o controle e esconde (ou mostra) os aparelhos dados.
    /// Retorna falso se o usuário recusou o UAC ou o HidHide não está instalado.
    /// </summary>
    public static bool Apply(IEnumerable<string> devicePaths, bool hide)
    {
        string? cli = CliPath;
        if (cli is null)
        {
            return false;
        }

        var args = new StringBuilder();
        if (hide)
        {
            args.Append($"--app-reg \"{Environment.ProcessPath}\" ");
        }

        foreach (string path in devicePaths)
        {
            args.Append(hide ? "--dev-hide " : "--dev-unhide ");
            args.Append('"').Append(ToInstanceId(path)).Append("\" ");
        }

        if (hide)
        {
            args.Append("--cloak-on");
        }

        return RunElevated(args.ToString().Trim());
    }

    private static bool RunElevated(string arguments)
    {
        string? cli = CliPath;
        if (cli is null)
        {
            return false;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(cli, arguments)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            process?.WaitForExit(10_000);
            return process is { HasExited: true, ExitCode: 0 };
        }
        catch (Win32Exception)
        {
            return false; // UAC recusado
        }
    }
}
