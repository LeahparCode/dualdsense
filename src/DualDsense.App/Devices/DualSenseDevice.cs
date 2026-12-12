using System.Diagnostics;
using DualDsense.Core.Control;
using DualDsense.Core.Protocol;
using HidSharp;

namespace DualDsense.App.Devices;

/// <summary>
/// Um DualSense aberto. Tem duas threads próprias: uma lê relatórios (bloqueante, sem polling)
/// e outra escreve só quando a saída muda, com limite de taxa. Nenhuma das duas toca na interface.
/// </summary>
public sealed class DualSenseDevice : IDisposable
{
    private const int MinWriteIntervalMs = 4;
    private const int ReadTimeoutMs = 1500;

    private readonly HidDevice _device;
    private readonly HidStream _stream;
    private readonly OutputReportBuilder _builder;
    private readonly Func<OutputState> _composeOutput;
    private readonly AutoResetEvent _writeSignal = new(false);
    private readonly CancellationTokenSource _cts = new();
    private readonly object _stateGate = new();
    private readonly Thread _reader;
    private readonly Thread _writer;

    private readonly int _outputLength;
    private ControllerState _state = ControllerState.Neutral;
    private int _disposed;
    private int _disconnectRaised;

    private DualSenseDevice(HidDevice device, HidStream stream, ConnectionType connection, Func<OutputState> composeOutput)
    {
        _device = device;
        _stream = stream;
        _composeOutput = composeOutput;
        Connection = connection;
        DevicePath = device.DevicePath;
        ProductName = DualSenseIds.ProductName(device.ProductID);
        _builder = new OutputReportBuilder(connection);
        int maxOutput = device.GetMaxOutputReportLength();
        _outputLength = maxOutput > 0 ? maxOutput : _builder.ReportSize;

        ReadDeviceInfo();

        _reader = new Thread(ReadLoop) { IsBackground = true, Name = "DualDsense leitura", Priority = ThreadPriority.AboveNormal };
        _writer = new Thread(WriteLoop) { IsBackground = true, Name = "DualDsense escrita" };
    }

    public string DevicePath { get; }
    public string ProductName { get; }
    public ConnectionType Connection { get; }

    /// <summary>Endereço Bluetooth (MAC) do controle, quando foi possível ler.</summary>
    public ulong? BluetoothAddress { get; private set; }

    public string? FirmwareVersion { get; private set; }

    /// <summary>Chamado na thread de leitura a cada relatório. Mantenha o tratamento rápido.</summary>
    public event Action<DualSenseDevice, ControllerState>? StateReceived;

    /// <summary>Chamado uma vez quando o controle some (cabo removido, Bluetooth desligado).</summary>
    public event Action<DualSenseDevice>? Disconnected;

    public ControllerState State
    {
        get
        {
            lock (_stateGate)
            {
                return _state;
            }
        }
    }

    /// <summary>
    /// Abre o controle. Quando não dá, <paramref name="error"/> explica o motivo (vai para o diagnóstico).
    /// </summary>
    public static DualSenseDevice? TryOpen(HidDevice device, Func<OutputState> composeOutput, out string? error, out ProbeResult result)
    {
        error = null;
        result = ProbeResult.Failed;
        HidStream? stream = null;
        try
        {
            int inputLength = device.GetMaxInputReportLength();
            if (inputLength < DualSenseIds.UsbInputReportSize)
            {
                error = $"ignorado: relatório de entrada de {inputLength} bytes (não é a interface do controle)";
                result = ProbeResult.Ignored;
                return null;
            }

            if (!device.TryOpen(new OpenConfiguration(), out DeviceStream deviceStream, out Exception? openError) ||
                deviceStream is not HidStream hidStream)
            {
                error = "o Windows recusou abrir o controle" + (openError is null ? string.Empty : $" ({openError.GetType().Name}: {openError.Message})") +
                        ". Outro programa pode estar usando o controle com exclusividade, ou o HidHide está escondendo-o.";
                result = ProbeResult.Refused;
                return null;
            }

            stream = hidStream;
            stream.ReadTimeout = ReadTimeoutMs;
            stream.WriteTimeout = 1000;
            var connection = inputLength >= DualSenseIds.BtInputReportSize ? ConnectionType.Bluetooth : ConnectionType.Usb;
            var opened = new DualSenseDevice(device, stream, connection, composeOutput);
            stream = null; // agora pertence ao DualSenseDevice
            result = ProbeResult.Opened;
            return opened;
        }
        catch (Exception ex)
        {
            // Qualquer falha aqui não pode derrubar o app: vira diagnóstico e tentamos de novo depois.
            error = $"falha ao abrir: {ex.GetType().Name}: {ex.Message}";
            Debug.WriteLine($"Falha ao abrir {device.DevicePath}: {ex}");
            return null;
        }
        finally
        {
            stream?.Dispose();
        }
    }

    public void Start()
    {
        TryWrite(_builder.BuildLightbarRelease());
        _reader.Start();
        _writer.Start();
        RequestOutputUpdate();
    }

    /// <summary>Pede para reenviar a saída (cor, gatilhos, vibração). Barato: só acorda a thread de escrita.</summary>
    public void RequestOutputUpdate()
    {
        if (Volatile.Read(ref _disposed) == 0)
        {
            _writeSignal.Set();
        }
    }

    private void ReadDeviceInfo()
    {
        int featureLength = Math.Max(_device.GetMaxFeatureReportLength(), 64);

        // Ler a calibração também tira o Bluetooth do modo de relatório simples.
        TryGetFeature(DualSenseIds.FeatureCalibration, featureLength, out _);

        if (TryGetFeature(DualSenseIds.FeaturePairingInfo, featureLength, out var pairing) && pairing.Length >= 7)
        {
            ulong address = 0;
            for (int i = 6; i >= 1; i--)
            {
                address = (address << 8) | pairing[i];
            }

            BluetoothAddress = address == 0 ? null : address;
        }

        if (TryGetFeature(DualSenseIds.FeatureFirmwareInfo, featureLength, out var firmware) && firmware.Length >= 46)
        {
            int update = firmware[44] | (firmware[45] << 8);
            FirmwareVersion = $"{update >> 8}.{update & 0xFF:D2}";
            // A vibração "v2" (mais suave) existe a partir do firmware 2.21 (maior 2, menor 21).
            _builder.ImprovedRumble = update >= ((2 << 8) | 21);
        }
    }

    private bool TryGetFeature(byte reportId, int length, out byte[] buffer)
    {
        buffer = new byte[length];
        buffer[0] = reportId;
        try
        {
            _stream.GetFeature(buffer);
            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private void ReadLoop()
    {
        var buffer = new byte[Math.Max(_device.GetMaxInputReportLength(), DualSenseIds.BtInputReportSize)];
        var token = _cts.Token;
        int consecutiveTimeouts = 0;

        while (!token.IsCancellationRequested)
        {
            int count;
            try
            {
                count = _stream.Read(buffer, 0, buffer.Length);
                consecutiveTimeouts = 0;
            }
            catch (TimeoutException)
            {
                // O DualSense manda relatórios o tempo todo; vários timeouts seguidos = sumiu.
                if (++consecutiveTimeouts >= 4)
                {
                    break;
                }

                continue;
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
            {
                break;
            }

            if (count <= 0 || !InputReportParser.TryParse(buffer.AsSpan(0, count), Connection, out var state))
            {
                continue;
            }

            lock (_stateGate)
            {
                _state = state;
            }

            try
            {
                StateReceived?.Invoke(this, state);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Erro ao tratar entrada: {ex}");
            }
        }

        RaiseDisconnected();
    }

    private void WriteLoop()
    {
        var token = _cts.Token;
        var report = new byte[_builder.ReportSize];
        OutputState? lastSent = null;
        var clock = Stopwatch.StartNew();
        long lastWriteMs = -MinWriteIntervalMs;

        while (!token.IsCancellationRequested)
        {
            // Acorda ao pedido ou a cada 2 s, para corrigir algum relatório perdido.
            bool signaled = _writeSignal.WaitOne(2000);
            if (token.IsCancellationRequested)
            {
                break;
            }

            long wait = MinWriteIntervalMs - (clock.ElapsedMilliseconds - lastWriteMs);
            if (wait > 0)
            {
                Thread.Sleep((int)wait);
            }

            OutputState output;
            try
            {
                output = _composeOutput();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Erro ao montar saída: {ex}");
                continue;
            }

            if (signaled && lastSent is { } previous && previous == output)
            {
                continue;
            }

            _builder.Write(output, report);
            if (!TryWrite(report))
            {
                break;
            }

            lastSent = output;
            lastWriteMs = clock.ElapsedMilliseconds;
        }
    }

    private bool TryWrite(byte[] report)
    {
        // O Windows exige o tamanho exato do relatório declarado pelo aparelho (no USB costuma ser 48 bytes).
        // Todos os campos que usamos cabem nos primeiros 48, então cortar ou completar com zeros é seguro.
        if (report.Length != _outputLength)
        {
            var sized = new byte[_outputLength];
            Array.Copy(report, sized, Math.Min(report.Length, _outputLength));
            report = sized;
        }

        try
        {
            _stream.Write(report);
            return true;
        }
        catch (TimeoutException)
        {
            return true; // um relatório perdido não é desconexão
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            RaiseDisconnected();
            return false;
        }
    }

    private void RaiseDisconnected()
    {
        if (Interlocked.Exchange(ref _disconnectRaised, 1) == 0 && Volatile.Read(ref _disposed) == 0)
        {
            ThreadPool.QueueUserWorkItem(_ => Disconnected?.Invoke(this));
        }
    }

    /// <summary>Desliga vibração e efeitos antes de fechar, para o controle não ficar "preso" num efeito.</summary>
    private void SendNeutralOutput()
    {
        try
        {
            var neutral = OutputState.Default with { MicLed = MicLedMode.Off };
            TryWrite(_builder.Build(neutral));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or TimeoutException or InvalidOperationException)
        {
            // Já desconectado.
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        _cts.Cancel();
        _writeSignal.Set();
        if (_disconnectRaised == 0)
        {
            SendNeutralOutput();
        }

        _stream.Dispose();
        if (Thread.CurrentThread != _reader && _reader.IsAlive)
        {
            _reader.Join(500);
        }

        if (Thread.CurrentThread != _writer && _writer.IsAlive)
        {
            _writer.Join(500);
        }

        _writeSignal.Dispose();
        _cts.Dispose();
    }
}
