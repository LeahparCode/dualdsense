using System.Diagnostics;
using DualDsense.Core.Emulation;
using DualDsense.Core.Protocol;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;

namespace DualDsense.App.Emulation;

/// <summary>Um controle virtual (Xbox 360 ou DualShock 4) criado pelo ViGEmBus.</summary>
public interface IVirtualPad : IDisposable
{
    EmulationMode Mode { get; }

    /// <summary>Vibração pedida pelo jogo: motor grande (esquerdo) e pequeno (direito), 0-255.</summary>
    event Action<byte, byte>? RumbleRequested;

    void Submit(in ControllerState state, in EmulationOptions options);
}

/// <summary>
/// Acesso ao ViGEmBus. O cliente é criado sob demanda e compartilhado; se o driver não estiver
/// instalado, <see cref="IsAvailable"/> fica falso e o app continua funcionando sem emulação.
/// </summary>
public sealed class ViGEmHost : IDisposable
{
    private readonly object _gate = new();
    private ViGEmClient? _client;
    private bool _checked;

    public bool IsAvailable
    {
        get
        {
            lock (_gate)
            {
                EnsureClientLocked();
                return _client is not null;
            }
        }
    }

    public string? LastError { get; private set; }

    public IVirtualPad? Create(EmulationMode mode)
    {
        if (mode == EmulationMode.None)
        {
            return null;
        }

        lock (_gate)
        {
            EnsureClientLocked();
            if (_client is null)
            {
                return null;
            }

            try
            {
                return mode == EmulationMode.DualShock4
                    ? new Ds4Pad(_client.CreateDualShock4Controller())
                    : new XboxPad(_client.CreateXbox360Controller());
            }
            catch (Exception ex) when (ex is VigemAllocFailedException or VigemNoFreeSlotException or VigemBusAccessFailedException or VigemTargetUninitializedException)
            {
                LastError = ex.Message;
                Debug.WriteLine($"ViGEm: {ex}");
                return null;
            }
        }
    }

    /// <summary>Tenta de novo (útil depois que o usuário instala o driver).</summary>
    public void Retry()
    {
        lock (_gate)
        {
            _checked = false;
        }
    }

    private void EnsureClientLocked()
    {
        if (_checked)
        {
            return;
        }

        _checked = true;
        try
        {
            _client ??= new ViGEmClient();
            LastError = null;
        }
        catch (Exception ex) when (ex is VigemBusNotFoundException or VigemBusVersionMismatchException or VigemBusAccessFailedException or DllNotFoundException)
        {
            _client = null;
            LastError = ex is VigemBusVersionMismatchException
                ? "A versão do ViGEmBus instalada é incompatível."
                : "O driver ViGEmBus não está instalado.";
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _client?.Dispose();
            _client = null;
        }
    }
}

internal sealed class XboxPad : IVirtualPad
{
    private readonly IXbox360Controller _pad;
    private XboxState _last;
    private bool _hasLast;

    public XboxPad(IXbox360Controller pad)
    {
        _pad = pad;
        _pad.AutoSubmitReport = false;
        _pad.FeedbackReceived += OnFeedback;
        _pad.Connect();
    }

    public EmulationMode Mode => EmulationMode.Xbox360;

    public event Action<byte, byte>? RumbleRequested;

    public void Submit(in ControllerState state, in EmulationOptions options)
    {
        var x = XboxMapping.Map(state, options);
        if (_hasLast && x == _last)
        {
            return;
        }

        _last = x;
        _hasLast = true;
        _pad.SetButtonsFull(x.Buttons);
        _pad.LeftThumbX = x.LeftX;
        _pad.LeftThumbY = x.LeftY;
        _pad.RightThumbX = x.RightX;
        _pad.RightThumbY = x.RightY;
        _pad.LeftTrigger = x.LeftTrigger;
        _pad.RightTrigger = x.RightTrigger;
        _pad.SubmitReport();
    }

    private void OnFeedback(object sender, Nefarius.ViGEm.Client.Targets.Xbox360.Xbox360FeedbackReceivedEventArgs e) =>
        RumbleRequested?.Invoke(e.LargeMotor, e.SmallMotor);

    public void Dispose()
    {
        _pad.FeedbackReceived -= OnFeedback;
        try
        {
            _pad.Disconnect();
        }
        catch (VigemTargetNotPluggedInException)
        {
        }
    }
}

internal sealed class Ds4Pad : IVirtualPad
{
    private readonly IDualShock4Controller _pad;
    private readonly Ds4ReportBuilder _builder = new();
    private readonly byte[] _report = new byte[Ds4ReportBuilder.ReportSize];
    private readonly Thread _feedbackThread;
    private volatile bool _disposed;

    public Ds4Pad(IDualShock4Controller pad)
    {
        _pad = pad;
        _pad.AutoSubmitReport = false;
        _pad.Connect();
        _feedbackThread = new Thread(FeedbackLoop) { IsBackground = true, Name = "DualDsense DS4 vibração" };
        _feedbackThread.Start();
    }

    public EmulationMode Mode => EmulationMode.DualShock4;

    public event Action<byte, byte>? RumbleRequested;

    public void Submit(in ControllerState state, in EmulationOptions options)
    {
        // Sempre envia: giroscópio e acelerômetro mudam a cada relatório.
        _builder.Write(state, options, _report);
        _pad.SubmitRawReport(_report);
    }

    /// <summary>
    /// Lê o relatório de saída que o jogo manda ao DS4 virtual (ID 0x05):
    /// byte 1 = flags (0x01 = vibração), 4 = motor fraco (direito), 5 = motor forte (esquerdo).
    /// </summary>
    private void FeedbackLoop()
    {
        int failures = 0;
        while (!_disposed && failures < 10)
        {
            byte[] output;
            try
            {
                output = _pad.AwaitRawOutputReport(250, out bool timedOut).ToArray();
                failures = 0;
                if (timedOut)
                {
                    continue;
                }
            }
            catch (Exception ex) when (ex is VigemTargetNotPluggedInException or VigemTargetUninitializedException or ObjectDisposedException or InvalidOperationException or VigemBusInvalidHandleException)
            {
                break;
            }
            catch (Exception ex)
            {
                // Drivers ViGEmBus antigos não suportam esta chamada: desiste depois de algumas tentativas.
                Debug.WriteLine($"DS4 virtual: {ex.Message}");
                failures++;
                Thread.Sleep(250);
                continue;
            }

            if (output.Length >= 6 && output[0] == 0x05 && (output[1] & 0x01) != 0)
            {
                RumbleRequested?.Invoke(output[5], output[4]);
            }
        }
    }

    public void Dispose()
    {
        _disposed = true;
        try
        {
            _pad.Disconnect();
        }
        catch (VigemTargetNotPluggedInException)
        {
        }

        _feedbackThread.Join(500);
    }
}
