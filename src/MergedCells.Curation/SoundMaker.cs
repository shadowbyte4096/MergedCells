using MergedCells.Core;

namespace MergedCells.Curation;

// Turns a recipe's layers into samples. It follows how a browser's Web Audio plays the same numbers, because the sounds
// were chosen by ear on a web page
internal static class SoundMaker
{
    public const int SampleRate = 44100;

    private const double AttackSeconds = 0.004;

    private const double FeltSeconds = 0.03;

    // What a tone has died away to at its end, in full scale
    private const double Silent = 0.0001;

    private const double TrimBelow = 1 / 2000.0;

    private const double FadeSeconds = 0.005;

    private const double MaxPeak = 0.98;

    /// <summary>Throws <see cref="InvalidOperationException"/> when the layers together would clip.</summary>
    public static short[] Render(IReadOnlyList<SoundLayer> layers, EchoRecipe echo)
    {
        // One stream for every noise in the sound, so a rerun makes the same file
        var random = new GameRandom(1);
        var dry = new double[layers.Max(layer => Samples(layer.At + (layer is ToneLayer tone ? tone.Seconds : FeltSeconds))) + 1];
        foreach (var layer in layers)
        {
            if (layer is ToneLayer tone)
            {
                AddTone(dry, tone);
            }
            else if (layer is FeltLayer felt)
            {
                AddFelt(dry, felt, random);
            }
        }
        var sound = echo.Strength > 0 ? WithEcho(dry, echo, random) : dry;
        var peak = sound.Max(Math.Abs);
        if (peak > MaxPeak)
        {
            throw new InvalidOperationException($"The layers reach {peak:0.00} of full scale together; at most {MaxPeak:0.00} fits without clipping.");
        }
        return Finished(sound);
    }

    private static int Samples(double seconds) => (int)(seconds * SampleRate);

    private static void AddTone(double[] sound, ToneLayer tone)
    {
        var start = Samples(tone.At);
        var phase = 0.0;
        for (var i = 0; i < Samples(tone.Seconds) && start + i < sound.Length; i++)
        {
            var time = (double)i / SampleRate;
            var level = time < AttackSeconds
                ? tone.Strength * time / AttackSeconds
                : tone.Strength * Math.Pow(Silent / tone.Strength, (time - AttackSeconds) / (tone.Seconds - AttackSeconds));
            var wave = Math.Sin(phase);
            sound[start + i] += level * (tone.Triangle ? Math.Asin(wave) * 2 / Math.PI : wave);
            var pitch = tone.To is { } to ? tone.Pitch * Math.Pow(to / tone.Pitch, Math.Min(time / tone.Glide, 1)) : tone.Pitch;
            phase += 2 * Math.PI * pitch / SampleRate;
        }
    }

    private static void AddFelt(double[] sound, FeltLayer felt, GameRandom random)
    {
        // Web Audio's low-pass filter at its default Q of 1 dB
        var angle = 2 * Math.PI * felt.Cutoff / SampleRate;
        var alpha = Math.Sin(angle) / (2 * Math.Pow(10, 1 / 20.0));
        var (b1, a0, a1, a2) = (1 - Math.Cos(angle), 1 + alpha, -2 * Math.Cos(angle), 1 - alpha);
        var b0 = b1 / 2;
        var (x1, x2, y1, y2) = (0.0, 0.0, 0.0, 0.0);
        var start = Samples(felt.At);
        var length = Samples(FeltSeconds);
        for (var i = 0; i < length; i++)
        {
            var x = Noise(random) * Math.Pow(1 - (double)i / length, 4);
            var y = (b0 * x + b1 * x1 + b0 * x2 - a1 * y1 - a2 * y2) / a0;
            (x2, x1, y2, y1) = (x1, x, y1, y);
            sound[start + i] += felt.Strength * y;
        }
    }

    private static double[] WithEcho(double[] dry, EchoRecipe echo, GameRandom random)
    {
        var length = Samples(echo.Seconds);
        var room = new double[length];
        for (var i = 0; i < length; i++)
        {
            room[i] = Noise(random) * Math.Pow(1 - (double)i / length, echo.Power);
        }
        // Web Audio evens out a room's loudness this way
        var gain = echo.Strength * 0.00125 / Math.Sqrt(room.Sum(value => value * value) / length);
        var sound = new double[dry.Length + length];
        dry.CopyTo(sound, 0);
        for (var i = 0; i < dry.Length; i++)
        {
            var level = dry[i] * gain;
            for (var j = 0; j < length; j++)
            {
                sound[i + j] += level * room[j];
            }
        }
        return sound;
    }

    private static double Noise(GameRandom random) => random.NextUInt() / (double)uint.MaxValue * 2 - 1;

    // Cut once nothing can be heard, with a short fade so the cut can't click
    private static short[] Finished(double[] sound)
    {
        var length = Array.FindLastIndex(sound, sample => Math.Abs(sample) >= TrimBelow) + 1;
        var fade = Math.Min(Samples(FadeSeconds), length);
        var samples = new short[length];
        for (var i = 0; i < length; i++)
        {
            samples[i] = (short)Math.Round(sound[i] * Math.Min(1, (double)(length - 1 - i) / fade) * short.MaxValue);
        }
        return samples;
    }
}
