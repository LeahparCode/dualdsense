using System.Runtime.InteropServices;
using DualDsense.App.Devices;
using DualDsense.Core.Audio;
using DualDsense.Core.Protocol;
using DualDsense.Core.Settings;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace DualDsense.App.Audio;

/// <summary>
/// Vibração gerada pelo som do jogo. Captura o que o PC está tocando (WASAPI loopback), separa os
/// graves e manda:
/// <list type="bullet">
/// <item>para os atuadores hápticos do DualSense por USB: o controle aparece no Windows como uma placa de
/// som de 4 canais, e os canais 3 e 4 movem os atuadores (os canais 1 e 2 são o alto-falante);</item>
/// <item>para os motores de vibração nos outros casos (DualSense por Bluetooth e DualShock 4).</item>
/// </list>
/// Só roda quando o perfil ativo liga a opção e há controle conectado.
/// </summary>
public sealed class AudioHapticsEngine : IDisposable
{
    private static readonly string[] ControllerAudioNames = ["Wireless Controller", "DualSense"];

    private readonly SynchronizationContext _ui;
    private readonly System.Threading.Timer _watchdog;
    private MMDeviceEnumerator? _enumerator;
    private DefaultDeviceWatcher? _watcher;
    private LoopbackCapture? _capture;
    private HapticsProcessor? _processor;
    private volatile HapticOutput[] _outputs = [];
    private volatile ControllerSession[] _rumbleTargets = [];
    private float[] _samples = [];
    private float[] _processed = [];
    private string _outputSignature = string.Empty;
    private string _defaultDeviceId = string.Empty;
    private long _lastData;
    private long _lastRumble;
    private Profile _profile = new();
    private IReadOnlyList<ControllerSession> _sessions = [];
    private bool _disposed;

    public AudioHapticsEngine(SynchronizationContext ui)
    {
        _ui = ui;
        _watchdog = new System.Threading.Timer(_ => Watchdog(), null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Frase sobre o que está acontecendo, para a tela.</summary>
    public string Status { get; private set; } = "Desligada.";

    /// <summary>Verdadeiro quando o Windows manda o som do PC para o próprio controle (precisa mudar a saída padrão).</summary>
    public bool ControllerIsDefaultOutput { get; private set; }

    /// <summary>Verdadeiro quando o alto-falante do DualSense está em estéreo e precisa virar quadrifônico.</summary>
    public bool ControllerNeedsQuad { get; private set; }

    public bool Running => _capture is not null;

    /// <summary>Força atual dos graves (0-255), para o medidor da tela.</summary>
    public (byte Left, byte Right) Level => _processor is { } p && Running ? p.Rumble : ((byte)0, (byte)0);

    public event Action? StatusChanged;

    /// <summary>Liga, desliga ou ajusta conforme o perfil e os controles conectados. Chame na thread da interface.</summary>
    public void Configure(Profile profile, IReadOnlyList<ControllerSession> sessions)
    {
        if (_disposed)
        {
            return;
        }

        _profile = profile;
        _sessions = sessions;
        if (!profile.AudioHaptics || sessions.Count == 0)
        {
            Stop();
            SetStatus(profile.AudioHaptics ? "Esperando um controle ser conectado." : "Desligada.");
            return;
        }

        try
        {
            if (_capture is null)
            {
                StartCapture();
            }

            UpdateProcessor();
            UpdateOutputs();
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException)
        {
            Stop();
            SetStatus("Não foi possível ouvir o som do PC: " + ex.Message);
        }
    }

    private void StartCapture()
    {
        _enumerator ??= new MMDeviceEnumerator();
        if (_watcher is null)
        {
            _watcher = new DefaultDeviceWatcher(() => Post(Restart));
            _enumerator.RegisterEndpointNotificationCallback(_watcher);
        }

        if (!_enumerator.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia))
        {
            throw new InvalidOperationException("nenhuma saída de som ativa no Windows.");
        }

        using var device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        _defaultDeviceId = device.ID;
        var capture = new LoopbackCapture(_enumerator.GetDevice(device.ID));
        var format = capture.WaveFormat;
        _processor = new HapticsProcessor(format.SampleRate, format.Channels, _profile.AudioHapticsCutoff);
        capture.DataAvailable += OnData;
        capture.RecordingStopped += (_, e) =>
        {
            if (e.Exception is not null)
            {
                // A saída de som sumiu ou mudou: tenta de novo daqui a pouco.
                Post(() => _ = RestartLaterAsync());
            }
        };
        _capture = capture;
        _outputSignature = string.Empty; // a taxa de amostragem pode ter mudado: refaz as saídas
        capture.StartRecording();
        _watchdog.Change(50, 50);
    }

    private void UpdateProcessor()
    {
        if (_processor is null)
        {
            return;
        }

        _processor.Intensity = _profile.AudioHapticsIntensity / 100.0;
        _processor.Cutoff = _profile.AudioHapticsCutoff;
        _processor.SpeakerVolume = _profile.ControllerSpeakerVolume / 100.0;
    }

    /// <summary>Abre o áudio dos DualSense por USB (háptica de verdade) e decide quem usa os motores.</summary>
    private void UpdateOutputs()
    {
        var usbDualSenses = _sessions.Where(s => s.Device.Kind.IsDualSenseFamily() && s.Device.Connection == ConnectionType.Usb).ToArray();
        var endpoints = new List<MMDevice>();
        ControllerIsDefaultOutput = false;
        ControllerNeedsQuad = false;

        if (usbDualSenses.Length > 0 && _enumerator is not null)
        {
            foreach (var device in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                if (!IsControllerAudio(device))
                {
                    device.Dispose();
                    continue;
                }

                if (device.ID == _defaultDeviceId)
                {
                    ControllerIsDefaultOutput = true;
                    device.Dispose();
                    continue;
                }

                var mix = device.AudioClient.MixFormat;
                if (mix.Channels < 4 || !IsFloat32(mix))
                {
                    ControllerNeedsQuad |= mix.Channels < 4;
                    device.Dispose();
                    continue;
                }

                endpoints.Add(device);
            }
        }

        string signature = string.Join("|", endpoints.Select(e => e.ID));
        if (signature != _outputSignature)
        {
            foreach (var old in _outputs)
            {
                old.Dispose();
            }

            var opened = new List<HapticOutput>();
            foreach (var endpoint in endpoints)
            {
                try
                {
                    opened.Add(new HapticOutput(endpoint, _processor!.SampleRate));
                }
                catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException)
                {
                    endpoint.Dispose();
                }
            }

            _outputs = [.. opened];
            _outputSignature = signature;
        }
        else
        {
            foreach (var endpoint in endpoints)
            {
                endpoint.Dispose();
            }
        }

        bool haptics = _outputs.Length > 0;
        var previous = _rumbleTargets;
        _rumbleTargets = [.. _sessions.Where(s => !(haptics && usbDualSenses.Contains(s)))];
        foreach (var gone in previous.Except(_rumbleTargets))
        {
            gone.Composer.SetAudioRumble(0, 0);
        }

        SetStatus(DescribeState(haptics, usbDualSenses.Length > 0));
    }

    private string DescribeState(bool haptics, bool hasUsbDualSense)
    {
        if (ControllerIsDefaultOutput)
        {
            return "O Windows está mandando o som do PC para o controle. Escolha seus fones ou caixas de som como saída padrão para a vibração funcionar.";
        }

        if (hasUsbDualSense && !haptics)
        {
            return ControllerNeedsQuad
                ? "O alto-falante do DualSense está em estéreo. Em Configurações de som do Windows, abra \"Wireless Controller\" e escolha 4 canais (quadrifônico) para usar a háptica. Por enquanto vibra pelos motores."
                : "Não encontrei o áudio do DualSense no Windows. Vibrando pelos motores.";
        }

        if (haptics && _rumbleTargets.Length > 0)
        {
            return "Ligada: háptica no DualSense por cabo e motores nos outros controles.";
        }

        return haptics
            ? "Ligada: o som vira háptica no DualSense (cabo USB)."
            : "Ligada: o som vira vibração nos motores do controle.";
    }

    private static bool IsControllerAudio(MMDevice device)
    {
        string names = device.FriendlyName + " " + device.DeviceFriendlyName;
        return ControllerAudioNames.Any(n => names.Contains(n, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsFloat32(WaveFormat format) =>
        format.BitsPerSample == 32 &&
        (format.Encoding == WaveFormatEncoding.IeeeFloat ||
         (format is WaveFormatExtensible ext && ext.SubFormat == NAudio.Dmo.AudioMediaSubtypes.MEDIASUBTYPE_IEEE_FLOAT));

    private void OnData(object? sender, WaveInEventArgs e)
    {
        var processor = _processor;
        var capture = _capture;
        if (processor is null || capture is null || e.BytesRecorded == 0)
        {
            return;
        }

        var format = capture.WaveFormat;
        ReadOnlySpan<float> input;
        if (IsFloat32(format))
        {
            input = MemoryMarshal.Cast<byte, float>(e.Buffer.AsSpan(0, e.BytesRecorded));
        }
        else if (format.BitsPerSample == 16)
        {
            var pcm = MemoryMarshal.Cast<byte, short>(e.Buffer.AsSpan(0, e.BytesRecorded));
            EnsureLength(ref _samples, pcm.Length);
            for (int i = 0; i < pcm.Length; i++)
            {
                _samples[i] = pcm[i] / 32768f;
            }

            input = _samples.AsSpan(0, pcm.Length);
        }
        else
        {
            return;
        }

        int frames = input.Length / processor.InputChannels;
        EnsureLength(ref _processed, frames * HapticsProcessor.OutputChannels);
        frames = processor.Process(input, _processed);
        var block = _processed.AsSpan(0, frames * HapticsProcessor.OutputChannels);
        foreach (var output in _outputs)
        {
            output.Write(block);
        }

        Interlocked.Exchange(ref _lastData, Environment.TickCount64);
        SendRumble(processor.Rumble.Left, processor.Rumble.Right, force: false);
    }

    /// <summary>Sem som o Windows para de entregar dados: zera a vibração em vez de ficar presa ligada.</summary>
    private void Watchdog()
    {
        if (_processor is { } processor && Environment.TickCount64 - Interlocked.Read(ref _lastData) > 80)
        {
            processor.Silence();
            SendRumble(0, 0, force: true);
        }
    }

    private void SendRumble(byte left, byte right, bool force)
    {
        long now = Environment.TickCount64;
        if (!force && now - Interlocked.Read(ref _lastRumble) < 16)
        {
            return;
        }

        Interlocked.Exchange(ref _lastRumble, now);
        foreach (var session in _rumbleTargets)
        {
            session.Composer.SetAudioRumble(left, right);
        }
    }

    private static void EnsureLength(ref float[] buffer, int length)
    {
        if (buffer.Length < length)
        {
            buffer = new float[Math.Max(length, buffer.Length * 2)];
        }
    }

    private void Restart()
    {
        Stop();
        Configure(_profile, _sessions);
    }

    private async Task RestartLaterAsync()
    {
        await Task.Delay(1000).ConfigureAwait(true);
        Restart();
    }

    private void Stop()
    {
        _watchdog.Change(Timeout.Infinite, Timeout.Infinite);
        if (_capture is { } capture)
        {
            _capture = null;
            capture.DataAvailable -= OnData;
            try
            {
                capture.StopRecording();
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException)
            {
            }

            capture.Dispose();
        }

        foreach (var output in _outputs)
        {
            output.Dispose();
        }

        _outputs = [];
        _outputSignature = string.Empty;
        foreach (var session in _rumbleTargets)
        {
            session.Composer.SetAudioRumble(0, 0);
        }

        _rumbleTargets = [];
        _processor = null;
    }

    private void SetStatus(string status)
    {
        if (status == Status)
        {
            return;
        }

        Status = status;
        StatusChanged?.Invoke();
    }

    private void Post(Action action) => _ui.Post(_ =>
    {
        if (!_disposed)
        {
            action();
        }
    }, null);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop();
        _disposed = true;
        _watchdog.Dispose();
        if (_watcher is not null && _enumerator is not null)
        {
            try
            {
                _enumerator.UnregisterEndpointNotificationCallback(_watcher);
            }
            catch (COMException)
            {
            }
        }

        _enumerator?.Dispose();
    }

    /// <summary>Captura em loopback com buffer curto (o padrão do NAudio atrasa uns 100 ms).</summary>
    private sealed class LoopbackCapture(MMDevice device) : WasapiCapture(device, false, 30)
    {
        protected override AudioClientStreamFlags GetAudioClientStreamFlags() => AudioClientStreamFlags.Loopback;
    }

    /// <summary>Avisa quando a saída de som padrão do Windows muda (ex.: plugou fones).</summary>
    private sealed class DefaultDeviceWatcher(Action changed) : IMMNotificationClient
    {
        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
        {
            if (flow == DataFlow.Render && role == Role.Multimedia)
            {
                changed();
            }
        }

        public void OnDeviceStateChanged(string deviceId, DeviceState newState)
        {
        }

        public void OnDeviceAdded(string pwstrDeviceId)
        {
        }

        public void OnDeviceRemoved(string deviceId)
        {
        }

        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key)
        {
        }
    }
}

/// <summary>
/// Saída de áudio para um DualSense por USB: recebe blocos de 4 canais (alto-falante E/D, háptico E/D),
/// ajusta a taxa de amostragem e entrega ao Windows no formato do controle, com pouca latência.
/// </summary>
internal sealed class HapticOutput : IWaveProvider, IDisposable
{
    private readonly MMDevice _device;
    private readonly WasapiOut _player;
    private readonly LinearResampler _resampler;
    private readonly int _channels;
    private readonly float[] _ring;
    private readonly int _maxBuffered;
    private readonly object _gate = new();
    private float[] _scratch = [];
    private int _read;
    private int _count;

    public HapticOutput(MMDevice device, int inputRate)
    {
        _device = device;
        WaveFormat = device.AudioClient.MixFormat;
        _channels = WaveFormat.Channels;
        _resampler = new LinearResampler(inputRate, WaveFormat.SampleRate, HapticsProcessor.OutputChannels);
        _ring = new float[WaveFormat.SampleRate / 4 * _channels]; // 250 ms
        _maxBuffered = WaveFormat.SampleRate * 60 / 1000 * _channels; // acima de 60 ms descarta o mais antigo
        _player = new WasapiOut(device, AudioClientShareMode.Shared, true, 20);
        _player.Init(this);
        _player.Play();
    }

    public WaveFormat WaveFormat { get; }

    public void Write(ReadOnlySpan<float> block)
    {
        int inputFrames = block.Length / HapticsProcessor.OutputChannels;
        int maxFrames = _resampler.MaxOutputFrames(inputFrames);
        if (_scratch.Length < maxFrames * HapticsProcessor.OutputChannels)
        {
            _scratch = new float[maxFrames * HapticsProcessor.OutputChannels * 2];
        }

        int frames = _resampler.Process(block, _scratch);
        lock (_gate)
        {
            for (int f = 0; f < frames; f++)
            {
                for (int c = 0; c < _channels; c++)
                {
                    float value = c < HapticsProcessor.OutputChannels ? _scratch[f * HapticsProcessor.OutputChannels + c] : 0f;
                    _ring[(_read + _count) % _ring.Length] = value;
                    if (_count < _ring.Length)
                    {
                        _count++;
                    }
                    else
                    {
                        _read = (_read + 1) % _ring.Length;
                    }
                }
            }

            // Latência baixa: se acumulou demais (a captura chegou em rajada), pula para perto do fim.
            if (_count > _maxBuffered)
            {
                int drop = (_count - _maxBuffered / 2) / _channels * _channels;
                _read = (_read + drop) % _ring.Length;
                _count -= drop;
            }
        }
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        var target = MemoryMarshal.Cast<byte, float>(buffer.AsSpan(offset, count));
        lock (_gate)
        {
            int available = Math.Min(_count, target.Length) / _channels * _channels;
            for (int i = 0; i < available; i++)
            {
                target[i] = _ring[(_read + i) % _ring.Length];
            }

            _read = (_read + available) % _ring.Length;
            _count -= available;
            target[available..].Clear(); // faltou som: silêncio, nunca lixo
        }

        return count;
    }

    public void Dispose()
    {
        try
        {
            _player.Stop();
        }
        catch (COMException)
        {
        }

        _player.Dispose();
        _device.Dispose();
    }
}
