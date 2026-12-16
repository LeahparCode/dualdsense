namespace DualDsense.Core.Audio;

/// <summary>Filtro passa-baixa de 2ª ordem (biquad, receita do "Audio EQ Cookbook").</summary>
public sealed class LowPassFilter
{
    private double _b0, _b1, _b2, _a1, _a2;
    private double _x1, _x2, _y1, _y2;

    public LowPassFilter(double sampleRate, double cutoff) => Configure(sampleRate, cutoff);

    public void Configure(double sampleRate, double cutoff)
    {
        cutoff = Math.Clamp(cutoff, 10, sampleRate * 0.45);
        double w = 2 * Math.PI * cutoff / sampleRate;
        double alpha = Math.Sin(w) / (2 * 0.7071);
        double cos = Math.Cos(w);
        double a0 = 1 + alpha;
        _b0 = (1 - cos) / 2 / a0;
        _b1 = (1 - cos) / a0;
        _b2 = _b0;
        _a1 = -2 * cos / a0;
        _a2 = (1 - alpha) / a0;
    }

    public float Process(float x)
    {
        double y = _b0 * x + _b1 * _x1 + _b2 * _x2 - _a1 * _y1 - _a2 * _y2;
        _x2 = _x1;
        _x1 = x;
        _y2 = _y1;
        _y1 = Math.Abs(y) < 1e-20 ? 0 : y; // evita números desnormalizados (lentos) no silêncio
        return (float)_y1;
    }
}

/// <summary>
/// Transforma o som do PC em vibração. Para cada quadro de entrada gera 4 valores:
/// alto-falante esquerdo/direito (o som original) e háptico esquerdo/direito (só os graves,
/// com ganho e limitação suave). Também mede a "força" dos graves para os motores de vibração
/// (Bluetooth e DualShock 4), com subida rápida e descida suave.
/// </summary>
public sealed class HapticsProcessor
{
    /// <summary>Valores gerados por quadro de entrada.</summary>
    public const int OutputChannels = 4;

    private readonly int _channels;
    private readonly double _sampleRate;
    private readonly LowPassFilter[] _filters;
    private readonly LowPassFilter[] _filters2;
    private double _cutoff;
    private double _envelopeLeft;
    private double _envelopeRight;

    public HapticsProcessor(int sampleRate, int channels, double cutoff = 180)
    {
        _sampleRate = sampleRate;
        _channels = Math.Max(1, channels);
        _cutoff = cutoff;
        // Dois filtros em série por lado: corte mais íngreme (4ª ordem), sem chiado nos atuadores.
        _filters = [new LowPassFilter(sampleRate, cutoff), new LowPassFilter(sampleRate, cutoff)];
        _filters2 = [new LowPassFilter(sampleRate, cutoff), new LowPassFilter(sampleRate, cutoff)];
    }

    public int SampleRate => (int)_sampleRate;

    public int InputChannels => _channels;

    /// <summary>Intensidade, de 0 a 2 (100 % = 1).</summary>
    public double Intensity { get; set; } = 1;

    /// <summary>Volume do som repassado ao alto-falante do controle (0 = mudo).</summary>
    public double SpeakerVolume { get; set; }

    /// <summary>Frequência de corte em Hz: só o que estiver abaixo vira vibração.</summary>
    public double Cutoff
    {
        get => _cutoff;
        set
        {
            if (Math.Abs(value - _cutoff) < 0.5)
            {
                return;
            }

            _cutoff = value;
            foreach (var f in _filters.Concat(_filters2))
            {
                f.Configure(_sampleRate, value);
            }
        }
    }

    /// <summary>Força atual dos graves para os motores (0-255), esquerda e direita.</summary>
    public (byte Left, byte Right) Rumble => (ToMotor(_envelopeLeft), ToMotor(_envelopeRight));

    /// <summary>
    /// Processa quadros intercalados (<see cref="InputChannels"/> valores cada). Escreve
    /// <see cref="OutputChannels"/> valores por quadro em <paramref name="output"/> e devolve o número de quadros.
    /// </summary>
    public int Process(ReadOnlySpan<float> input, Span<float> output)
    {
        int frames = Math.Min(input.Length / _channels, output.Length / OutputChannels);
        double gain = Math.Clamp(Intensity, 0, 2) * 2.5;
        double speaker = Math.Clamp(SpeakerVolume, 0, 1);

        // Envelope: ataque ~5 ms, soltura ~120 ms.
        double attack = 1 - Math.Exp(-1 / (0.005 * _sampleRate));
        double release = 1 - Math.Exp(-1 / (0.120 * _sampleRate));

        for (int i = 0; i < frames; i++)
        {
            var frame = input.Slice(i * _channels, _channels);
            float left = frame[0];
            float right = _channels > 1 ? frame[1] : left;
            if (_channels >= 4)
            {
                // 5.1/7.1: centro e LFE (subwoofer) têm boa parte dos graves.
                float extra = frame[2] * 0.7f + frame[3];
                left += extra;
                right += extra;
            }

            float lowLeft = _filters2[0].Process(_filters[0].Process(left));
            float lowRight = _filters2[1].Process(_filters[1].Process(right));
            float hapticLeft = SoftClip(lowLeft * gain);
            float hapticRight = SoftClip(lowRight * gain);

            var o = output.Slice(i * OutputChannels, OutputChannels);
            o[0] = (float)(Math.Clamp(frame[0], -1f, 1f) * speaker);
            o[1] = (float)(Math.Clamp(_channels > 1 ? frame[1] : frame[0], -1f, 1f) * speaker);
            o[2] = hapticLeft;
            o[3] = hapticRight;

            _envelopeLeft = Follow(_envelopeLeft, Math.Abs(hapticLeft), attack, release);
            _envelopeRight = Follow(_envelopeRight, Math.Abs(hapticRight), attack, release);
        }

        return frames;
    }

    /// <summary>Zera o envelope (ex.: quando o som para de chegar).</summary>
    public void Silence()
    {
        _envelopeLeft = 0;
        _envelopeRight = 0;
    }

    private static double Follow(double env, double level, double attack, double release) =>
        env + (level - env) * (level > env ? attack : release);

    /// <summary>Limita sem estalar: cresce linear no começo e se aproxima de ±1 suavemente.</summary>
    private static float SoftClip(double x) => (float)Math.Clamp(x / (1 + Math.Abs(x)) * 1.6, -1, 1);

    private static byte ToMotor(double envelope)
    {
        // Abaixo de um piso é ruído; acima, curva suave para os motores responderem cedo.
        double v = (envelope - 0.02) / 0.6;
        return v <= 0 ? (byte)0 : (byte)Math.Round(Math.Pow(Math.Min(1, v), 0.7) * 255);
    }
}

/// <summary>Converte a taxa de amostragem por interpolação linear (suficiente para vibração e voz).</summary>
public sealed class LinearResampler
{
    private readonly int _channels;
    private readonly double _step;
    private readonly float[] _last;
    private double _position; // posição fracionária em relação ao último quadro guardado
    private bool _primed;

    public LinearResampler(int inputRate, int outputRate, int channels)
    {
        _channels = channels;
        _step = (double)inputRate / outputRate;
        _last = new float[channels];
    }

    public bool IsPassthrough => Math.Abs(_step - 1) < 1e-9;

    /// <summary>Quantos quadros de saída cabem, no máximo, para <paramref name="inputFrames"/> de entrada.</summary>
    public int MaxOutputFrames(int inputFrames) => (int)Math.Ceiling(inputFrames / _step) + 2;

    public int Process(ReadOnlySpan<float> input, Span<float> output)
    {
        int inputFrames = input.Length / _channels;
        if (IsPassthrough)
        {
            int n = Math.Min(inputFrames * _channels, output.Length);
            input[..n].CopyTo(output);
            return n / _channels;
        }

        int written = 0;
        int maxOut = output.Length / _channels;
        for (int i = 0; i < inputFrames; i++)
        {
            var current = input.Slice(i * _channels, _channels);
            if (!_primed)
            {
                current.CopyTo(_last);
                _primed = true;
                continue;
            }

            // Gera as amostras entre o quadro anterior (_last) e o atual.
            while (_position < 1 && written < maxOut)
            {
                float t = (float)_position;
                var o = output.Slice(written * _channels, _channels);
                for (int c = 0; c < _channels; c++)
                {
                    o[c] = _last[c] + (current[c] - _last[c]) * t;
                }

                written++;
                _position += _step;
            }

            _position -= 1;
            current.CopyTo(_last);
        }

        return written;
    }
}
