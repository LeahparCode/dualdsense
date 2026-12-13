using DualDsense.Core.Settings;

namespace DualDsense.App;

internal sealed record CommandLineOptions(string? GameName, string? FileLocation, bool Minimized, bool Restart = false, bool DemoToast = false);

/// <summary>Lê os argumentos de linha de comando e passa argumentos de uma segunda instância para a primeira.</summary>
internal static class CommandLine
{
    private static string PendingFile => Path.Combine(SettingsStore.DefaultDirectory, "pendente.txt");

    public static CommandLineOptions Parse(string[] args)
    {
        string? game = null;
        string? file = null;
        bool minimized = false;
        bool restart = false;
        bool demoToast = false;

        for (int i = 0; i < args.Length; i++)
        {
            string arg = args[i];
            string? Next() => i + 1 < args.Length ? args[++i] : null;

            if (arg.Equals("--GameName", StringComparison.OrdinalIgnoreCase))
            {
                game = Next();
            }
            else if (arg.Equals("--FileLocation", StringComparison.OrdinalIgnoreCase))
            {
                file = Next()?.Trim('"');
            }
            else if (arg.Equals("--minimized", StringComparison.OrdinalIgnoreCase) || arg.Equals("/minimized", StringComparison.OrdinalIgnoreCase))
            {
                minimized = true;
            }
            else if (arg.Equals("--restart", StringComparison.OrdinalIgnoreCase))
            {
                restart = true;
            }
            else if (arg.Equals("--exemplo-aviso", StringComparison.OrdinalIgnoreCase))
            {
                demoToast = true;
            }
        }

        return new CommandLineOptions(game, string.IsNullOrWhiteSpace(file) ? null : file, minimized, restart, demoToast);
    }

    public static void WritePending(CommandLineOptions options)
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.DefaultDirectory);
            File.WriteAllLines(PendingFile, [options.GameName ?? string.Empty, options.FileLocation ?? string.Empty]);
        }
        catch (IOException)
        {
        }
    }

    public static CommandLineOptions? TakePending()
    {
        try
        {
            if (!File.Exists(PendingFile))
            {
                return null;
            }

            string[] lines = File.ReadAllLines(PendingFile);
            File.Delete(PendingFile);
            string? game = lines.Length > 0 && lines[0].Length > 0 ? lines[0] : null;
            string? file = lines.Length > 1 && lines[1].Length > 0 ? lines[1] : null;
            return new CommandLineOptions(game, file, Minimized: true);
        }
        catch (IOException)
        {
            return null;
        }
    }
}
