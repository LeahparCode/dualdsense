using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using DualDsense.App.Emulation;
using DualDsense.App.Platform;
using DualDsense.Core.Protocol;

namespace DualDsense.App.Devices;

public enum MissingControllerCause
{
    /// <summary>Há controle conectado e aberto: nada a diagnosticar.</summary>
    None,

    /// <summary>O Windows não vê nenhum DualSense (desligado, não pareado ou sem cabo de dados).</summary>
    NotConnected,

    /// <summary>Outro programa de controle está aberto e pode estar segurando o DualSense.</summary>
    OtherAppRunning,

    /// <summary>O Windows vê o controle, mas ele não aparece ou não abre para o app: típico do HidHide.</summary>
    HiddenOrBlocked,

    /// <summary>O controle aparece mas falhou ao abrir por outro motivo.</summary>
    OpenFailed,
}

/// <summary>Resumo do porquê o controle não aparece, com texto pronto para a tela.</summary>
public sealed record ControllerDiagnosis(
    MissingControllerCause Cause,
    string Title,
    string Advice,
    IReadOnlyList<string> WindowsDevices,
    IReadOnlyList<DeviceProbe> Probes,
    IReadOnlyList<string> ConflictingApps);

/// <summary>
/// Explica por que um DualSense não foi detectado, comparando o que o Windows lista
/// (Gerenciador de Dispositivos) com o que o app conseguiu abrir.
/// </summary>
public static class ControllerDiagnostics
{
    // Programas que costumam segurar o DualSense com exclusividade ou escondê-lo.
    private static readonly string[] KnownControllerApps = ["DSX", "DualSenseX", "DualSenseY", "DS4Windows", "DS4Windows.Updater", "InputMapper"];

    public static ControllerDiagnosis Diagnose(ControllerHub hub)
    {
        var windowsDevices = SafeFindPnp();
        var probes = hub.Probes;
        var conflicting = FindConflictingApps();

        if (hub.Sessions.Count > 0)
        {
            return new(MissingControllerCause.None, string.Empty, string.Empty, windowsDevices, probes, conflicting);
        }

        if (windowsDevices.Count == 0 && probes.Count == 0)
        {
            return new(MissingControllerCause.NotConnected,
                "O Windows não está vendo nenhum DualSense",
                "Pelo cabo: use um cabo USB-C de dados (alguns só carregam). Pelo Bluetooth: aperte o botão PS para reconectar; " +
                "se não voltar, remova o controle em Configurações do Windows > Bluetooth, segure PS + Create até a luz piscar rápido e pareie de novo.",
                windowsDevices, probes, conflicting);
        }

        if (conflicting.Count > 0)
        {
            return new(MissingControllerCause.OtherAppRunning,
                "Outro programa pode estar usando o controle",
                $"Feche {string.Join(", ", conflicting)} (inclusive pelo ícone perto do relógio) e clique em \"Procurar de novo\".",
                windowsDevices, probes, conflicting);
        }

        bool openedNothing = probes.All(p => p.Status != "aberto");
        if (probes.Count == 0 || probes.Any(p => p.Status.Contains("recusou", StringComparison.Ordinal)))
        {
            string advice = HidHide.IsInstalled
                ? "O HidHide está instalado e provavelmente está escondendo o controle (é comum para quem usava o DSX/DualSenseX). " +
                  "Clique em \"Liberar o DualDsense no HidHide\" e aceite a permissão de administrador. Se já liberou, clique em \"Reiniciar o DualDsense\"."
                : "O Windows vê o controle, mas não deixou o DualDsense abri-lo. Feche programas como Steam, DSX ou DS4Windows e clique em \"Procurar de novo\". " +
                  "Se continuar, desligue e ligue o Bluetooth do PC.";
            return new(MissingControllerCause.HiddenOrBlocked, "O controle está conectado, mas bloqueado para o DualDsense",
                advice, windowsDevices, probes, conflicting);
        }

        if (openedNothing)
        {
            var first = probes.FirstOrDefault(p => !p.Status.StartsWith("ignorado", StringComparison.Ordinal)) ?? probes[0];
            return new(MissingControllerCause.OpenFailed, "O controle apareceu, mas não abriu",
                $"Motivo: {first.Status}. Clique em \"Procurar de novo\"; se continuar, copie o diagnóstico e envie para o suporte.",
                windowsDevices, probes, conflicting);
        }

        return new(MissingControllerCause.None, string.Empty, string.Empty, windowsDevices, probes, conflicting);
    }

    /// <summary>Texto completo para colar num pedido de ajuda (não contém dados pessoais além dos IDs do aparelho).</summary>
    public static string BuildReport(ControllerHub hub, ViGEmHost vigem)
    {
        var d = Diagnose(hub);
        var sb = new StringBuilder();
        string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "?";
        sb.AppendLine($"DualDsense {version} — diagnóstico de {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Windows: {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        sb.AppendLine($".NET: {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine($"Executável: {Environment.ProcessPath}");
        sb.AppendLine();
        sb.AppendLine($"Resultado: {d.Cause} {d.Title}");
        sb.AppendLine();
        sb.AppendLine($"Gerenciador de Dispositivos ({d.WindowsDevices.Count}):");
        foreach (string id in d.WindowsDevices)
        {
            sb.AppendLine($"  {(DualSenseIds.IsBluetoothInstanceId(id) ? "BT " : "USB")} {id}");
        }

        sb.AppendLine();
        sb.AppendLine($"Aparelhos HID da Sony vistos pelo app ({d.Probes.Count}):");
        foreach (var p in d.Probes)
        {
            sb.AppendLine($"  PID {p.ProductId:X4} · entrada {p.InputLength} · saída {p.OutputLength} · recurso {p.FeatureLength}");
            sb.AppendLine($"    {p.Path}");
            sb.AppendLine($"    {p.Status}");
        }

        if (hub.EnumerationError is { } error)
        {
            sb.AppendLine($"  Erro ao listar aparelhos: {error}");
        }

        sb.AppendLine();
        sb.AppendLine($"Controles abertos: {hub.Sessions.Count}");
        foreach (var s in hub.Sessions)
        {
            sb.AppendLine($"  {s.Device.ProductName} · {s.Device.Connection} · firmware {s.Device.FirmwareVersion ?? "?"} · bateria {s.Device.State.BatteryPercent}% · emulação {s.ActiveEmulation}");
        }

        sb.AppendLine();
        sb.AppendLine($"Programas concorrentes abertos: {(d.ConflictingApps.Count == 0 ? "nenhum" : string.Join(", ", d.ConflictingApps))}");
        sb.AppendLine($"HidHide instalado: {(HidHide.IsInstalled ? "sim" : "não")}");
        sb.AppendLine($"ViGEmBus: {(vigem.IsAvailable ? "ok" : vigem.LastError ?? "indisponível")}");
        return sb.ToString();
    }

    private static IReadOnlyList<string> SafeFindPnp()
    {
        try
        {
            return PnpDevices.FindDualSense();
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or ExternalException)
        {
            return [];
        }
    }

    private static IReadOnlyList<string> FindConflictingApps()
    {
        var found = new List<string>();
        foreach (string name in KnownControllerApps)
        {
            Process[] processes = Process.GetProcessesByName(name);
            if (processes.Length > 0)
            {
                found.Add(name);
            }

            foreach (var p in processes)
            {
                p.Dispose();
            }
        }

        return found;
    }
}
