using DualDsense.Core.Audio;
using DualDsense.Core.Control;
using DualDsense.Core.Settings;
using Xunit;

namespace DualDsense.Tests;

public class AudioHapticsTests
{
    private static float[] Sine(double hz, int rate, int frames, int channels, float amplitude = 0.8f)
    {
        var data = new float[frames * channels];
        for (int i = 0; i < frames; i++)
        {
            float v = (float)(Math.Sin(2 * Math.PI * hz * i / rate) * amplitude);
            for (int c = 0; c < channels; c++)
            {
                data[i * channels + c] = v;
            }
        }

        return data;
    }

    private static double Peak(float[] output, int channel, int skipFrames)
    {
        double peak = 0;
        for (int i = skipFrames; i < output.Length / HapticsProcessor.OutputChannels; i++)
        {
            peak = Math.Max(peak, Math.Abs(output[i * HapticsProcessor.OutputChannels + channel]));
        }

        return peak;
    }

    [Fact]
    public void BassBecomesHapticsAndRumble()
    {
        var processor = new HapticsProcessor(48000, 2, cutoff: 180);
        var input = Sine(60, 48000, 4800, 2);
        var output = new float[4800 * 4];

        Assert.Equal(4800, processor.Process(input, output));
        Assert.True(Peak(output, 2, 1000) > 0.5);
        Assert.True(Peak(output, 3, 1000) > 0.5);
        Assert.True(processor.Rumble.Left > 150);
        Assert.Equal(0, Peak(output, 0, 0)); // alto-falante desligado por padrão
    }

    [Fact]
    public void TrebleIsFilteredOut()
    {
        var processor = new HapticsProcessor(48000, 2, cutoff: 180);
        var input = Sine(4000, 48000, 4800, 2);
        var output = new float[4800 * 4];
        processor.Process(input, output);

        Assert.True(Peak(output, 2, 1000) < 0.02);
        Assert.Equal(0, processor.Rumble.Left);
    }

    [Fact]
    public void IntensityZeroIsSilent()
    {
        var processor = new HapticsProcessor(48000, 2) { Intensity = 0 };
        var output = new float[4800 * 4];
        processor.Process(Sine(60, 48000, 4800, 2), output);

        Assert.Equal(0, Peak(output, 2, 0));
        Assert.Equal((byte)0, processor.Rumble.Right);
    }

    [Fact]
    public void SpeakerCarriesOriginalSoundWhenEnabled()
    {
        var processor = new HapticsProcessor(48000, 2) { SpeakerVolume = 0.5 };
        var output = new float[480 * 4];
        processor.Process(Sine(1000, 48000, 480, 2), output);

        Assert.InRange(Peak(output, 0, 0), 0.38, 0.41);
    }

    [Fact]
    public void SurroundLowFrequencyChannelIsIncluded()
    {
        // 5.1 com som só no LFE (canal 3).
        var input = new float[4800 * 6];
        var sine = Sine(50, 48000, 4800, 1);
        for (int i = 0; i < 4800; i++)
        {
            input[i * 6 + 3] = sine[i];
        }

        var processor = new HapticsProcessor(48000, 6);
        var output = new float[4800 * 4];
        processor.Process(input, output);

        Assert.True(Peak(output, 2, 1000) > 0.5);
    }

    [Fact]
    public void EnvelopeFallsAfterSilence()
    {
        var processor = new HapticsProcessor(48000, 2);
        var output = new float[48000 * 4];
        processor.Process(Sine(60, 48000, 4800, 2), output);
        byte loud = processor.Rumble.Left;
        processor.Process(new float[48000 * 2], output);

        Assert.True(loud > 100);
        Assert.Equal((byte)0, processor.Rumble.Left);
    }

    [Theory]
    [InlineData(44100, 48000)]
    [InlineData(48000, 44100)]
    [InlineData(48000, 48000)]
    public void ResamplerKeepsDurationAndShape(int inputRate, int outputRate)
    {
        var resampler = new LinearResampler(inputRate, outputRate, 2);
        var input = Sine(100, inputRate, inputRate, 2);
        var output = new float[resampler.MaxOutputFrames(inputRate) * 2];
        int frames = 0;
        // Em blocos de 10 ms, como chega da captura.
        int block = inputRate / 100;
        for (int start = 0; start < inputRate; start += block)
        {
            frames += resampler.Process(input.AsSpan(start * 2, block * 2), output.AsSpan(frames * 2));
        }

        Assert.InRange(frames, outputRate - 2, outputRate + 1);
        // Uma amostra do meio confere com o seno esperado na taxa de saída.
        int probe = outputRate / 2 + 13;
        double expected = Math.Sin(2 * Math.PI * 100 * probe / outputRate) * 0.8;
        Assert.InRange(output[probe * 2], expected - 0.05, expected + 0.05);
    }

    [Fact]
    public void AudioRumbleMixesWithGameRumble()
    {
        var composer = new OutputComposer();
        composer.SetProfile(new Profile { RumbleIntensity = 100 });
        composer.SetGameRumble(100, 10);
        composer.SetAudioRumble(50, 200);

        var state = composer.Compose();
        Assert.Equal(100, state.RumbleLeft);
        Assert.Equal(200, state.RumbleRight);

        composer.SetAudioRumble(0, 0);
        Assert.Equal(10, composer.Compose().RumbleRight);
    }

    [Fact]
    public void SoundVibrationSettingsAreKeptAndClamped()
    {
        var settings = new AppSettings
        {
            Profiles = [new Profile { AudioHaptics = true, AudioHapticsIntensity = 999, AudioHapticsCutoff = 5, ControllerSpeakerVolume = 40 }],
        }.Normalize();
        var p = settings.Profiles[0];

        Assert.True(p.AudioHaptics);
        Assert.Equal(200, p.AudioHapticsIntensity);
        Assert.Equal(40, p.AudioHapticsCutoff);
        Assert.Equal(40, p.ControllerSpeakerVolume);
        Assert.False(new Profile().AudioHaptics); // desligada por padrão
    }
}
