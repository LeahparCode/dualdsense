using DualDsense.App.Devices;
using DualDsense.Core.Protocol;

namespace DualDsense.App.UI;

/// <summary>Textos dos avisos de controle (conectado, desconectado, carregando, bateria fraca).</summary>
internal static class ToastMessages
{
    public static ToastContent Connected(ControllerSession session)
    {
        var state = session.Device.State;
        bool charging = state.BatteryStatus is BatteryStatus.Charging;
        string subtitle = state.BatteryPercent < 0
            ? $"Controle {session.PlayerSlot} · {(session.Device.Connection == ConnectionType.Usb ? "USB" : "Bluetooth")}"
            : $"Bateria {state.BatteryPercent}%" + (charging ? " · carregando" : string.Empty);
        return new ToastContent(ToastKind.Connected, $"{session.Device.ProductName} conectado", subtitle,
            session.PlayerSlot, state.BatteryPercent, charging);
    }

    public static ToastContent Disconnected(string productName, int slot) =>
        new(ToastKind.Disconnected, $"{productName} desconectado", $"Controle {slot}", slot, -1, false);

    public static ToastContent Charging(ControllerSession session)
    {
        int percent = session.Device.State.BatteryPercent;
        return new ToastContent(ToastKind.Charging, $"{session.Device.ProductName} carregando", $"Bateria {percent}%",
            session.PlayerSlot, percent, true);
    }

    public static ToastContent LowBattery(ControllerSession session)
    {
        int percent = session.Device.State.BatteryPercent;
        return new ToastContent(ToastKind.LowBattery, $"{session.Device.ProductName} com bateria fraca",
            $"{percent}% restantes · conecte o carregador", session.PlayerSlot, percent, false);
    }

    /// <summary>Os quatro avisos de exemplo (botão em Configurações e opção --exemplo-aviso).</summary>
    public static IEnumerable<ToastContent> Examples(string productName)
    {
        yield return new ToastContent(ToastKind.Connected, $"{productName} conectado", "Bateria 80%", 1, 80, false);
        yield return new ToastContent(ToastKind.Charging, $"{productName} carregando", "Bateria 40%", 1, 40, true);
        yield return new ToastContent(ToastKind.LowBattery, $"{productName} com bateria fraca", "10% restantes · conecte o carregador", 1, 10, false);
        yield return new ToastContent(ToastKind.Disconnected, $"{productName} desconectado", "Controle 2", 2, -1, false);
    }
}
