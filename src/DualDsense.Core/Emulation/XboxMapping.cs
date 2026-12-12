using DualDsense.Core.Protocol;

namespace DualDsense.Core.Emulation;

/// <summary>Estado de um controle Xbox 360 virtual.</summary>
public readonly record struct XboxState(
    ushort Buttons,
    short LeftX,
    short LeftY,
    short RightX,
    short RightY,
    byte LeftTrigger,
    byte RightTrigger);

/// <summary>Converte o estado do DualSense para o Xbox 360 (botões na posição física, não no nome).</summary>
public static class XboxMapping
{
    // Bits de botão do XUSB.
    public const ushort Up = 0x0001;
    public const ushort Down = 0x0002;
    public const ushort Left = 0x0004;
    public const ushort Right = 0x0008;
    public const ushort Start = 0x0010;
    public const ushort Back = 0x0020;
    public const ushort LeftThumb = 0x0040;
    public const ushort RightThumb = 0x0080;
    public const ushort LeftShoulder = 0x0100;
    public const ushort RightShoulder = 0x0200;
    public const ushort Guide = 0x0400;
    public const ushort A = 0x1000;
    public const ushort B = 0x2000;
    public const ushort X = 0x4000;
    public const ushort Y = 0x8000;

    public static XboxState Map(in ControllerState s, in EmulationOptions options)
    {
        ushort buttons = 0;
        buttons |= s.DPad switch
        {
            DPad.Up => Up,
            DPad.UpRight => (ushort)(Up | Right),
            DPad.Right => Right,
            DPad.DownRight => (ushort)(Down | Right),
            DPad.Down => Down,
            DPad.DownLeft => (ushort)(Down | Left),
            DPad.Left => Left,
            DPad.UpLeft => (ushort)(Up | Left),
            _ => 0,
        };

        if (s.IsPressed(Buttons.Cross)) buttons |= A;
        if (s.IsPressed(Buttons.Circle)) buttons |= B;
        if (s.IsPressed(Buttons.Square)) buttons |= X;
        if (s.IsPressed(Buttons.Triangle)) buttons |= Y;
        if (s.IsPressed(Buttons.L1)) buttons |= LeftShoulder;
        if (s.IsPressed(Buttons.R1)) buttons |= RightShoulder;
        if (s.IsPressed(Buttons.L3)) buttons |= LeftThumb;
        if (s.IsPressed(Buttons.R3)) buttons |= RightThumb;
        if (s.IsPressed(Buttons.Options)) buttons |= Start;
        if (s.IsPressed(Buttons.Create) || s.IsPressed(Buttons.Touchpad)) buttons |= Back;
        if (s.IsPressed(Buttons.PS) || (options.MapMuteButton && s.IsPressed(Buttons.Mute))) buttons |= Guide;

        var (lx, ly) = StickMath.ApplyDeadzone(s.LeftX, s.LeftY, options.LeftDeadzone);
        var (rx, ry) = StickMath.ApplyDeadzone(s.RightX, s.RightY, options.RightDeadzone);

        return new XboxState(
            buttons,
            StickMath.ToXboxAxis(lx, invert: false),
            StickMath.ToXboxAxis(ly, invert: true),
            StickMath.ToXboxAxis(rx, invert: false),
            StickMath.ToXboxAxis(ry, invert: true),
            StickMath.ApplyTriggerThreshold(s.L2, options.LeftTriggerThreshold),
            StickMath.ApplyTriggerThreshold(s.R2, options.RightTriggerThreshold));
    }
}
