using System.Buffers.Binary;
using MergedCells.Curation;

namespace MergedCells.Core.Tests;

public class MusicMakerTests
{
    private const int Rate = MusicMaker.SampleRate;

    private static readonly MusicPhrase Chord = new([new PadChord([220], 0, 2)], []);

    private static MusicFile File(double wet) => new(
        new MusicEcho(Seconds: 0.5, Dry: 1, wet, Power: 1, Smooth: 1),
        new PadSound(Strength: 0.3, RiseSeconds: 1, RisePart: 0.35, HoldPart: 0.55, [new PadPartial(1, 1, 0)]),
        [new TonePartial(1, 1, 0.5)],
        0.1,
        []);

    private static int Peak(IEnumerable<short> samples) => samples.Max(sample => Math.Abs((int)sample));

    [Fact]
    public void A_chord_rises_from_silence()
    {
        var left = MusicMaker.Render(File(wet: 0), Chord).Left;

        Assert.InRange(Peak(left.Take(Rate / 50)), 0, Peak(left) / 20);
    }

    [Fact]
    public void A_chord_falls_back_to_silence()
    {
        var left = MusicMaker.Render(File(wet: 0), Chord).Left;

        Assert.InRange(Peak(left.TakeLast(Rate / 50)), 0, Peak(left) / 20);
    }

    [Fact]
    public void A_chord_reaches_its_strength()
    {
        Assert.Equal(0.3 * short.MaxValue, Peak(MusicMaker.Render(File(wet: 0), Chord).Left), 0.01 * short.MaxValue);
    }

    [Fact]
    public void A_glass_note_starts_at_its_time()
    {
        var left = MusicMaker.Render(File(wet: 0), new MusicPhrase([], [new GlassNote(440, 0.5)])).Left;

        Assert.Equal(0.5, Array.FindIndex(left, sample => sample != 0) / (double)Rate, 0.001);
    }

    [Fact]
    public void An_echo_carries_on_after_the_notes()
    {
        Assert.True(MusicMaker.Render(File(wet: 1), Chord).Left.Length > MusicMaker.Render(File(wet: 0), Chord).Left.Length + Rate / 10);
    }

    [Fact]
    public void The_two_sides_differ()
    {
        var (left, right) = MusicMaker.Render(File(wet: 1), Chord);

        Assert.NotEqual(left, right);
    }

    [Fact]
    public void The_two_sides_are_as_long()
    {
        var (left, right) = MusicMaker.Render(File(wet: 1), Chord);

        Assert.Equal(left.Length, right.Length);
    }

    [Fact]
    public void A_rerun_makes_the_same_samples()
    {
        Assert.Equal(MusicMaker.Render(File(wet: 1), Chord).Right, MusicMaker.Render(File(wet: 1), Chord).Right);
    }

    [Fact]
    public void Notes_too_loud_together_are_refused()
    {
        var loud = new MusicPhrase([.. Enumerable.Repeat(Chord.Pad[0], 4)], []);

        Assert.Throws<InvalidOperationException>(() => MusicMaker.Render(File(wet: 0), loud));
    }

    [Fact]
    public void Stereo_file_says_so()
    {
        var bytes = WavFile.Write(Rate, [1, 2], [3, 4]);

        Assert.Equal((2, Rate), (BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(22)), BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(24))));
    }

    [Fact]
    public void Stereo_file_interleaves_its_sides()
    {
        var bytes = WavFile.Write(Rate, [1, 2], [3, 4]);

        Assert.Equal([1, 3, 2, 4], Enumerable.Range(0, 4).Select(i => BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(44 + 2 * i))));
    }
}
