using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using DualDsense.App.Emulation;
using DualDsense.App.Platform;
using DualDsense.Core.Control;

namespace DualDsense.App.Devices;

/// <summary>Resumo do porquê o controle não aparece, com texto pronto para a tela.</summary>
public sealed record ControllerDiagnosis(
    MissingControllerCause Cause,
    string Title,
    string Advice,
    IReadOnlyList<PnpDeviceInfo> WindowsDevices,
    IReadOnlyList<DeviceProbe> Probes,
    IReadOnlyList<string> ConflictingApps);

/// <summary>
/// Explica por que um DualSense não foi detectado. A decisão fica em <see cref="ConnectionDiagnosis"/>
/// (testada); aqui só coletamos os dados do Windows e escrevemos as mensagens.
/// </summary>
public static class ControllerDiagnostics
{
    // Nomes de processo de programas que costumam segurar o controle com exclusividade ou escondê-lo.
    private static readonly string[] KnownControllerApps = ["DSX", "DualSenseX", "DualSenseY", "DS4Windows", "InputMapper"];

    private const string RepairSteps =
        "Para parear de novo: 1) em Configurações do Windows > Bluetooth e dispositivos, remova o controle; " +
        "2) com o controle desligado, segure o botão pequeno à esquerda do touchpad (Create no DualSense, Share no DualShock 4) + PS até a luz piscar rápido; " +
        "3) clique em Adicionar dispositivo > Bluetooth e escolha \"DualSense Wireless Controller\" ou \"Wireless Controller\" (DualShock 4).";

    public static ControllerDiagnosis Diagnose(ControllerHub hub)
    {
        var windowsDevices = SafeFindPnp();
        var probes = hub.Probes;
        var conflicting = FindConflictingApps();
        var cause = ConnectionDiagnosis.Classify(hub.Sessions.Count, windowsDevices, probes.Select(p => p.Result).ToList(), conflicting.Count);

        (string title, string advice) = cause switch
        {
            MissingControllerCause.NotConnected => (
                "O Windows não está vendo nenhum DualSense ou DualShock 4",
                "Pelo cabo: use um cabo USB de dados (alguns só carregam; o DualSense usa USB-C e o DualShock 4, micro-USB). Pelo Bluetooth: o controle ainda não foi pareado com este PC. " + RepairSteps),

            MissingControllerCause.PairedNotConnected => (
                "O controle está pareado, mas não está conectado ao PC",
                "Aperte o botão PS. Se a luz piscar um pouco e apagar, o controle está tentando se conectar a outro aparelho " +
                "(como um PS5 em que foi usado depois) ou o pareamento no Windows estragou. " + RepairSteps),

            MissingControllerCause.DriverProblem => (
                "O Windows está com erro no driver do controle",
                $"O Gerenciador de Dispositivos mostra o código de problema {windowsDevices.Where(d => d.HasProblem).Select(d => d.ProblemCode).FirstOrDefault()}. " +
                "Remover e parear de novo costuma resolver. " + RepairSteps),

            MissingControllerCause.OtherAppRunning => (
                "Outro programa pode estar usando o controle",
                "Há outro programa de controle aberto. Feche-o (inclusive pelo ícone perto do relógio) e clique em \"Procurar de novo\"."),

            MissingControllerCause.HiddenOrBlocked => (
                "O controle está conectado, mas o DualDsense não consegue abri-lo",
                HidHide.IsInstalled
                    ? "Pode ser o HidHide escondendo o controle. Clique em \"Liberar o DualDsense no HidHide\" e aceite a permissão de administrador; " +
                      "se já liberou, clique em \"Reiniciar o DualDsense\". Se continuar, feche a Steam e outros programas de controle."
                    : "Feche a Steam e outros programas de controle e clique em \"Procurar de novo\". Se continuar, desligue e ligue o Bluetooth do PC."),

            MissingControllerCause.OpenFailed => (
                "O controle apareceu, mas não abriu",
                $"Motivo: {probes.FirstOrDefault(p => p.Result != ProbeResult.Ignored)?.Status ?? probes.FirstOrDefault()?.Status}. " +
                "Clique em \"Procurar de novo\"; se continuar, copie o diagnóstico e envie para o suporte."),

            _ => (string.Empty, string.Empty),
        };

        return new(cause, title, advice, windowsDevices, probes, conflicting);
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
        foreach (var device in d.WindowsDevices)
        {
            string kind = device.IsHidCollection ? "HID      " : device.IsBluetoothPairing ? "PAREAMENTO" : "OUTRO    ";
            string state = device.HasProblem ? $"problema {device.ProblemCode}" : device.Started ? "funcionando" : "parado";
            sb.AppendLine($"  {kind} {state} · {device.InstanceId}");
        }

        sb.AppendLine();
        sb.AppendLine($"Aparelhos HID da Sony vistos pelo app ({d.Probes.Count}):");
        foreach (var p in d.Probes)
        {
            sb.AppendLine($"  PID {p.ProductId:X4} · entrada {p.InputLength} · saída {p.OutputLength} · recurso {p.FeatureLength} · {p.Result}");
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

    private static IReadOnlyList<PnpDeviceInfo> SafeFindPnp()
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
