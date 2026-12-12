using DualDsense.Core.Protocol;
using DualDsense.Core.Triggers;

namespace DualDsense.Core.GameBridge;

/// <summary>Um pedido vindo de um jogo ou mod (UDP ou arquivo de texto).</summary>
public abstract record GameCommand(int ControllerIndex);

public sealed record TriggerCommand(int ControllerIndex, TriggerSide Side, TriggerConfig Config) : GameCommand(ControllerIndex);

public sealed record TriggerThresholdCommand(int ControllerIndex, TriggerSide Side, byte Threshold) : GameCommand(ControllerIndex);

public sealed record LightbarCommand(int ControllerIndex, byte Red, byte Green, byte Blue) : GameCommand(ControllerIndex);

public sealed record PlayerLedCommand(int ControllerIndex, byte Leds) : GameCommand(ControllerIndex);

public sealed record MicLedCommand(int ControllerIndex, MicLedMode Mode) : GameCommand(ControllerIndex);

/// <summary>Volta para as configurações do usuário (perfil ativo).</summary>
public sealed record ResetCommand(int ControllerIndex) : GameCommand(ControllerIndex);
