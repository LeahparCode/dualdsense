using System.Diagnostics;
using DualDsense.Core.Control;
using DualDsense.Core.Protocol;
using HidSharp;

namespace DualDsense.App.Devices;

/// <summary>
/// Um controle aberto (DualSense, DualSense Edge ou DualShock 4). Tem duas threads próprias: uma lê relatórios (bloqueante, sem polling)
/// e outra escreve só quando a saída muda, com limite de taxa. Nenhuma das duas toca na interface.
/// </summary>
public sealed class ControllerDevice : IDisposable
{
    private const int MinWriteIntervalMs = 4;
    private const int ReadTimeoutMs = 1500;

    private readonly HidDevice _device;
    private readonly HidStream _stream;
    private readonly IOutputReportBuilder _builder;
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

    private ControllerDevice(HidDevice device, HidStream stream, ControllerKind kind, ConnectionType connection, Func<OutputState> composeOutput)
    {
        _device = device;
        _stream = stream;
        _composeOutput = composeOutput;
        Kind = kind;
        Connection = connection;
        DevicePath = device.DevicePath;
        ProductName = ControllerIds.ProductName(kind);
        _builder = OutputReportBuilders.For(kind, connection);
        int maxOutput = device.GetMaxOutputReportLength();
        _outputLength = maxOutput > 0 ? maxOutput : _builder.ReportSize;

        ReadDeviceInfo();

        _reader = new Thread(ReadLoop) { IsBackground = true, Name = "DualDsense leitura", Priority = ThreadPriority.AboveNormal };
        _writer = new Thread(WriteLoop) { IsBackground = true, Name = "DualDsense escrita" };
    }

    public string DevicePath { get; }
    public string ProductName { get; }
    public ControllerKind Kind { get; }

    /// <summary>Gatilhos adaptativos, LEDs de jogador e botão de microfone só existem no DualSense.</summary>
    public bool HasAdaptiveTriggers => Kind.IsDualSenseFamily();
    public ConnectionType Connection { get; }

    /// <summary>Endereço Bluetooth (MAC) do controle, quando foi possível ler.</summary>
    public ulong? BluetoothAddress { get; private set; }

    public string? FirmwareVersion { get; private set; }

    /// <summary>Chamado na thread de leitura a cada relatório. Mantenha o tratamento rápido.</summary>
    public event Action<ControllerDevice, ControllerState>? StateReceived;

    /// <summary>Chamado uma vez quando o controle some (cabo removido, Bluetooth desligado).</summary>
    public event Action<ControllerDevice>? Disconnected;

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
    public static ControllerDevice? TryOpen(HidDevice device, Func<OutputState> composeOutput, out string? error, out ProbeResult result)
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
            var kind = ControllerIds.Identify(device.VendorID, device.ProductID) ?? ControllerKind.DualSense;
            var connection = inputLength >= DualSenseIds.BtInputReportSize ? ConnectionType.Bluetooth : ConnectionType.Usb;
            var opened = new ControllerDevice(device, stream, kind, connection, composeOutput);
            stream = null; // agora pertence ao ControllerDevice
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

    private bool _started;

    public void Start()
    {
        _started = true;
        if (_builder.BuildInitialReport() is { } initial)
        {
            TryWrite(initial);
        }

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

    // Relatórios de recurso do DualShock 4.
    private const byte Ds4FeatureCalibrationUsb = 0x02;
    private const byte Ds4FeatureCalibrationBt = 0x05;
    private const byte Ds4FeaturePairingInfo = 0x12;

    private void ReadDeviceInfo()
    {
        int featureLength = Math.Max(_device.GetMaxFeatureReportLength(), 64);

        if (Kind == ControllerKind.DualShock4)
        {
            // Ler a calibração tira o Bluetooth do modo de relatório simples (0x01) para o completo (0x11).
            TryGetFeature(Connection == ConnectionType.Usb ? Ds4FeatureCalibrationUsb : Ds4FeatureCalibrationBt, featureLength, out _);
            if (TryGetFeature(Ds4FeaturePairingInfo, featureLength, out var ds4Pairing) && ds4Pairing.Length >= 7)
            {
                BluetoothAddress = ReadAddress(ds4Pairing);
            }

            BluetoothAddress ??= AddressFromSerial();
            return;
        }

        // Ler a calibração também tira o Bluetooth do modo de relatório simples.
        TryGetFeature(DualSenseIds.FeatureCalibration, featureLength, out _);

        if (TryGetFeature(DualSenseIds.FeaturePairingInfo, featureLength, out var pairing) && pairing.Length >= 7)
        {
            BluetoothAddress = ReadAddress(pairing);
        }

        BluetoothAddress ??= AddressFromSerial();

        if (TryGetFeature(DualSenseIds.FeatureFirmwareInfo, featureLength, out var firmware) && firmware.Length >= 46)
        {
            int update = firmware[44] | (firmware[45] << 8);
            FirmwareVersion = $"{update >> 8}.{update & 0xFF:D2}";
            // A vibração "v2" (mais suave) existe a partir do firmware 2.21 (maior 2, menor 21).
            if (_builder is OutputReportBuilder dualSense)
            {
                dualSense.ImprovedRumble = update >= ((2 << 8) | 21);
            }
        }
    }

    /// <summary>MAC nos bytes 1 a 6, do menos para o mais significativo (formato do BLUETOOTH_ADDRESS).</summary>
    private static ulong? ReadAddress(byte[] report)
    {
        ulong address = 0;
        for (int i = 6; i >= 1; i--)
        {
            address = (address << 8) | report[i];
        }

        return address == 0 ? null : address;
    }

    /// <summary>No Bluetooth o Windows costuma expor o MAC como número de série (ex.: "a4ae12345678").</summary>
    private ulong? AddressFromSerial()
    {
        try
        {
            string hex = new string((_device.GetSerialNumber() ?? string.Empty).Where(Uri.IsHexDigit).ToArray());
            return hex.Length == 12 && ulong.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out ulong value) && value != 0
                ? value
                : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or NotSupportedException or UnauthorizedAccessException)
        {
            return null;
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

            if (count <= 0 || !InputReports.TryParse(Kind, buffer.AsSpan(0, count), Connection, out var state))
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
        // USB: o Windows exige o tamanho declarado pelo aparelho (no DualSense costuma ser 48 bytes; todos os
        // campos que usamos cabem nele, então cortar ou completar com zeros é seguro).
        // Bluetooth: o aparelho declara até 547 bytes (relatórios de áudio), mas o de luz e vibração tem
        // exatamente 78; mandamos esse tamanho, como o DS4Windows.
        int length = Connection == ConnectionType.Usb ? _outputLength : _builder.ReportSize;
        if (report.Length != length)
        {
            var sized = new byte[length];
            Array.Copy(report, sized, Math.Min(report.Length, length));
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
        if (_started && _disconnectRaised == 0)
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
