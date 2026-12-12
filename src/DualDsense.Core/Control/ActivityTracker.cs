using DualDsense.Core.Protocol;

namespace DualDsense.Core.Control;

/// <summary>
/// Diz há quanto tempo o controle está parado (sem botões, gatilhos ou analógicos fora do centro).
/// Giroscópio é ignorado de propósito: um controle em cima da mesa ainda "treme" nos sensores.
/// </summary>
public sealed class ActivityTracker
{
    private const int StickThreshold = 24;
    private const int TriggerThreshold = 16;

    private long _lastActivityTicks;
    private ControllerState _last = ControllerState.Neutral;

    public ActivityTracker(long nowTicks) => _lastActivityTicks = nowTicks;

    public void Update(in ControllerState state, long nowTicks)
    {
        bool active =
            state.Buttons != Buttons.None ||
            state.DPad != DPad.None ||
            state.L2 > TriggerThreshold || state.R2 > TriggerThreshold ||
            Math.Abs(state.LeftX - 128) > StickThreshold || Math.Abs(state.LeftY - 128) > StickThreshold ||
            Math.Abs(state.RightX - 128) > StickThreshold || Math.Abs(state.RightY - 128) > StickThreshold ||
            state.Touch1.Active != _last.Touch1.Active;

        if (active)
        {
            _lastActivityTicks = nowTicks;
        }

        _last = state;
    }

    public TimeSpan IdleFor(long nowTicks) => TimeSpan.FromTicks(Math.Max(0, nowTicks - _lastActivityTicks));

    public void Touch(long nowTicks) => _lastActivityTicks = nowTicks;
}
