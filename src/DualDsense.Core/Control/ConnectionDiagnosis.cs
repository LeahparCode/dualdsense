namespace DualDsense.Core.Control;

/// <summary>Um DualSense como o Gerenciador de Dispositivos do Windows o vê.</summary>
/// <param name="InstanceId">ID de instância (ex.: "HID\VID_054C&amp;PID_0CE6..." ou "BTHENUM\{00001124...}...").</param>
/// <param name="Started">O driver está rodando.</param>
/// <param name="ProblemCode">Código de problema do Gerenciador de Dispositivos (0 = nenhum; 10 = não pôde iniciar; 22 = desativado...).</param>
public sealed record PnpDeviceInfo(string InstanceId, bool Started, int ProblemCode)
{
    /// <summary>A coleção HID: só existe quando o controle está de fato conectado e funcionando.</summary>
    public bool IsHidCollection => InstanceId.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase);

    /// <summary>O registro do pareamento Bluetooth: existe mesmo com o controle desligado ou ligado a outro aparelho.</summary>
    public bool IsBluetoothPairing => InstanceId.StartsWith(@"BTHENUM\", StringComparison.OrdinalIgnoreCase);

    public bool HasProblem => ProblemCode != 0;
}

/// <summary>Resultado da tentativa do app de abrir um aparelho HID.</summary>
public enum ProbeResult
{
    Opened,

    /// <summary>A interface não é a do controle (ex.: áudio); não é erro.</summary>
    Ignored,

    /// <summary>O Windows recusou abrir (exclusividade de outro programa ou bloqueio).</summary>
    Refused,

    /// <summary>Abriu, mas falhou depois (leitura de informações, início da sessão).</summary>
    Failed,
}

public enum MissingControllerCause
{
    /// <summary>Há controle aberto, ou nada a explicar.</summary>
    None,

    /// <summary>O Windows não conhece nenhum DualSense presente.</summary>
    NotConnected,

    /// <summary>Pareado no Bluetooth, mas sem conexão ativa (desligado, ligado a um PS5, ou pareamento corrompido).</summary>
    PairedNotConnected,

    /// <summary>O Gerenciador de Dispositivos mostra erro no driver do controle.</summary>
    DriverProblem,

    /// <summary>Outro programa de controle está aberto e pode estar segurando o DualSense.</summary>
    OtherAppRunning,

    /// <summary>O controle está conectado no Windows, mas não aparece ou é recusado para o app (HidHide, por exemplo).</summary>
    HiddenOrBlocked,

    /// <summary>O controle aparece, mas falhou ao abrir por outro motivo.</summary>
    OpenFailed,
}

/// <summary>
/// Decide por que nenhum controle aparece, cruzando o que o Windows lista com o que o app conseguiu abrir.
/// </summary>
public static class ConnectionDiagnosis
{
    public static MissingControllerCause Classify(
        int openControllers,
        IReadOnlyCollection<PnpDeviceInfo> windowsDevices,
        IReadOnlyCollection<ProbeResult> probes,
        int conflictingApps)
    {
        if (openControllers > 0)
        {
            return MissingControllerCause.None;
        }

        var hid = windowsDevices.Where(d => d.IsHidCollection).ToList();
        bool anyBluetoothPairing = windowsDevices.Any(d => d.IsBluetoothPairing);

        if (windowsDevices.Any(d => d.HasProblem) && !hid.Any(d => d.Started && !d.HasProblem))
        {
            return MissingControllerCause.DriverProblem;
        }

        if (hid.Count == 0 && probes.Count == 0)
        {
            return anyBluetoothPairing ? MissingControllerCause.PairedNotConnected : MissingControllerCause.NotConnected;
        }

        if (conflictingApps > 0)
        {
            return MissingControllerCause.OtherAppRunning;
        }

        if (probes.Count == 0 || probes.Contains(ProbeResult.Refused))
        {
            return MissingControllerCause.HiddenOrBlocked;
        }

        if (!probes.Contains(ProbeResult.Opened))
        {
            return MissingControllerCause.OpenFailed;
        }

        return MissingControllerCause.None;
    }
}
