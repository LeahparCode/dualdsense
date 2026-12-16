using DualDsense.Core.Protocol;

namespace DualDsense.Core.Control;

public enum BatteryAlert
{
    None,

    /// <summary>O controle foi ligado ao carregador (estava descarregando).</summary>
    ChargingStarted,

    /// <summary>A carga chegou ao limite de bateria fraca.</summary>
    LowBattery,
}

/// <summary>
/// Decide quando avisar sobre a bateria de um controle. A primeira leitura só serve de base
/// (o aviso de conexão já mostra a carga). Bateria fraca avisa uma vez e só volta a avisar
/// depois que o controle carregar ou passar 10 pontos acima do limite.
/// </summary>
public sealed class BatteryAlerts
{
    private BatteryStatus? _lastStatus;
    private bool _lowWarned;

    public BatteryAlert Update(int percent, BatteryStatus status, int lowThreshold)
    {
        if (percent < 0 || status == BatteryStatus.Unknown)
        {
            return BatteryAlert.None;
        }

        var previous = _lastStatus;
        _lastStatus = status;

        bool charging = status is BatteryStatus.Charging or BatteryStatus.Full;
        if (charging || percent > lowThreshold + 10)
        {
            _lowWarned = false;
        }

        if (previous is null)
        {
            // Primeira leitura: se já começou fraco, avisa; senão, só guarda o estado.
            return LowNow(percent, charging, lowThreshold) ? MarkLow() : BatteryAlert.None;
        }

        if (previous == BatteryStatus.Discharging && status == BatteryStatus.Charging)
        {
            return BatteryAlert.ChargingStarted;
        }

        return LowNow(percent, charging, lowThreshold) ? MarkLow() : BatteryAlert.None;
    }

    private bool LowNow(int percent, bool charging, int threshold) =>
        threshold > 0 && !charging && !_lowWarned && percent <= threshold;

    private BatteryAlert MarkLow()
    {
        _lowWarned = true;
        return BatteryAlert.LowBattery;
    }
}

/// <summary>Números dos controles (1, 2, 3...): cada um pega a menor vaga livre e a devolve ao sair.</summary>
public sealed class PlayerSlots
{
    private readonly SortedSet<int> _taken = [];
    private readonly object _gate = new();

    public int Take()
    {
        lock (_gate)
        {
            int slot = 1;
            while (_taken.Contains(slot))
            {
                slot++;
            }

            _taken.Add(slot);
            return slot;
        }
    }

    public void Release(int slot)
    {
        lock (_gate)
        {
            _taken.Remove(slot);
        }
    }
}
