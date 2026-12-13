using MergedCells.Core;

namespace MergedCells.Curation;

// Turns a phrase into stereo samples. Like SoundMaker, it follows how a browser plays the same numbers
internal static class MusicMaker
{
    public const int SampleRate = WorkRate / Keep;

    private const int WorkRate = 44100;

    // Every second sample is kept. Nothing in the music comes near the highest pitch that leaves, 11 kHz
    private const int Keep = 2;

    private const double AttackSeconds = 0.004;

    // What a glass note has died away to at its end, in full scale
    private const double Silent = 0.0001;

    private const double TrimBelow = 1 / 2000.0;

    private const double FadeSeconds = 0.05;

    private const double MaxPeak = 0.98;

    /// <summary>Throws <see cref="InvalidOperationException"/> when the notes together would clip.</summary>
    public static (short[] Left, short[] Right) Render(MusicFile file, MusicPhrase phrase)
    {
        var ends = phrase.Pad.Select(chord => chord.At + chord.Seconds)
            .Concat(phrase.Glass.Select(note => note.At + file.Glass.Max(partial => partial.Seconds)));
        var plain = new double[Samples(ends.Max()) + 1];
        foreach (var chord in phrase.Pad)
        {
            AddChord(plain, file.Pad, chord);
        }
        foreach (var note in phrase.Glass)
        {
            AddGlass(plain, file, note);
        }
        var (left, right) = WithEcho(plain, file.Echo);
        var peak = left.Concat(right).Max(Math.Abs);
        if (peak > MaxPeak)
        {
            throw new InvalidOperationException($"The notes reach {peak:0.00} of full scale together; at most {MaxPeak:0.00} fits without clipping.");
        }
        return Finished(left, right);
    }

    private static int Samples(double seconds) => (int)(seconds * WorkRate);

    private static void AddChord(double[] sound, PadSound pad, PadChord chord)
    {
        var rise = Math.Min(pad.RiseSeconds, chord.Seconds * pad.RisePart);
        var fallAt = chord.Seconds * pad.HoldPart;
        var start = Samples(chord.At);
        foreach (var pitch in chord.Pitches)
        {
            foreach (var partial in pad.Partials)
            {
                var strength = pad.Strength / Math.Sqrt(chord.Pitches.Count) * partial.Strength;
                var turn = 2 * Math.PI * pitch * partial.Times * Math.Pow(2, partial.Cents / 1200) / WorkRate;
                for (var i = 0; i < Samples(chord.Seconds); i++)
                {
                    var time = (double)i / WorkRate;
                    var level = time < rise ? time / rise : time < fallAt ? 1 : (chord.Seconds - time) / (chord.Seconds - fallAt);
                    sound[start + i] += strength * level * Math.Sin(turn * i);
                }
            }
        }
    }

    private static void AddGlass(double[] sound, MusicFile file, GlassNote note)
    {
        var start = Samples(note.At);
        foreach (var partial in file.Glass)
        {
            var strength = file.GlassStrength * partial.Strength;
            var turn = 2 * Math.PI * note.Pitch * partial.Times / WorkRate;
            for (var i = 0; i < Samples(partial.Seconds); i++)
            {
                var time = (double)i / WorkRate;
                var level = time < AttackSeconds
                    ? strength * time / AttackSeconds
                    : strength * Math.Pow(Silent / strength, (time - AttackSeconds) / (partial.Seconds - AttackSeconds));
                sound[start + i] += level * Math.Sin(turn * i);
            }
        }
    }

    // Each side has a room of its own, which is what makes the sound wide
    private static (double[] Left, double[] Right) WithEcho(double[] plain, MusicEcho echo)
    {
        var dry = plain.Select(sample => sample * echo.Dry).ToArray();
        if (echo.Wet == 0)
        {
            return (dry, dry);
        }
        var random = new GameRandom(1);
        var rooms = new[] { Room(echo, random), Room(echo, random) };
        // Web Audio evens out a room's loudness this way
        var gain = echo.Wet * 0.00125 / Math.Sqrt(rooms.Average(room => room.Average(value => value * value)));
        var sides = rooms.Select(room =>
        {
            var side = Convolution.Of(plain, room);
            for (var i = 0; i < side.Length; i++)
            {
                side[i] = side[i] * gain + (i < dry.Length ? dry[i] : 0);
            }
            return side;
        }).ToArray();
        return (sides[0], sides[1]);
    }

    private static double[] Room(MusicEcho echo, GameRandom random)
    {
        var room = new double[Samples(echo.Seconds)];
        var low = 0.0;
        for (var i = 0; i < room.Length; i++)
        {
            low += echo.Smooth * (random.NextUInt() / (double)uint.MaxValue * 2 - 1 - low);
            room[i] = low * Math.Pow(1 - (double)i / room.Length, echo.Power);
        }
        return room;
    }

    // Cut once nothing can be heard on either side, with a fade so the cut can't click
    private static (short[] Left, short[] Right) Finished(double[] left, double[] right)
    {
        bool Heard(double sample) => Math.Abs(sample) >= TrimBelow;
        var last = Math.Max(Array.FindLastIndex(left, Heard), Array.FindLastIndex(right, Heard));
        var length = (last + Keep) / Keep;
        var fade = Math.Min((int)(FadeSeconds * SampleRate), length);
        short[] Side(double[] samples) =>
            [.. Enumerable.Range(0, length).Select(i => (short)Math.Round(samples[i * Keep] * Math.Min(1, (double)(length - 1 - i) / fade) * short.MaxValue))];
        return (Side(left), Side(right));
    }
}
