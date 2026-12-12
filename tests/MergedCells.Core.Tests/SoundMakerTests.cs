using MergedCells.Curation;

namespace MergedCells.Core.Tests;

public class SoundMakerTests
{
    private const int Rate = SoundMaker.SampleRate;

    private static readonly EchoRecipe NoEcho = new(0.1, 0, 1);

    private static short[] Tone(double pitch, double seconds, double at = 0) =>
        SoundMaker.Render([new ToneLayer(Triangle: false, pitch, To: null, Glide: 0, Strength: 0.5, seconds, at)], NoEcho);

    private static int Peak(IEnumerable<short> samples) => samples.Max(sample => Math.Abs((int)sample));

    [Fact]
    public void Tone_has_its_pitch()
    {
        var middle = Tone(440, 1)[(Rate / 10)..(Rate / 2)];

        var rises = Enumerable.Range(1, middle.Length - 1).Where(i => middle[i - 1] < 0 && middle[i] >= 0).ToArray();

        Assert.Equal(440, (rises.Length - 1) * (double)Rate / (rises[^1] - rises[0]), 2.0);
    }

    [Fact]
    public void Gliding_tone_ends_at_its_second_pitch()
    {
        var samples = SoundMaker.Render([new ToneLayer(false, 880, 220, 0.1, 0.5, 2, 0)], NoEcho);
        var after = samples[(Rate / 5)..(Rate / 2)];

        var rises = Enumerable.Range(1, after.Length - 1).Where(i => after[i - 1] < 0 && after[i] >= 0).ToArray();

        Assert.Equal(220, (rises.Length - 1) * (double)Rate / (rises[^1] - rises[0]), 2.0);
    }

    [Fact]
    public void Tone_starts_at_its_time()
    {
        var samples = Tone(440, 1, at: 0.1);

        Assert.All(samples.Take(Rate / 10), sample => Assert.Equal(0, sample));
        Assert.NotEqual(0, Peak(samples.Skip(Rate / 10).Take(Rate / 50)));
    }

    [Fact]
    public void Tone_dies_away()
    {
        var samples = Tone(440, 1);
        var tenth = samples.Length / 10;

        Assert.True(Peak(samples[^tenth..]) < Peak(samples[..tenth]) / 100.0);
    }

    [Fact]
    public void Felt_lasts_a_moment()
    {
        var samples = SoundMaker.Render([new FeltLayer(0.5, 1500, 0)], NoEcho);

        Assert.InRange(samples.Length, Rate / 200, Rate / 20);
    }

    [Fact]
    public void Echo_rings_on_after_the_sound()
    {
        var dry = SoundMaker.Render([new FeltLayer(0.5, 1500, 0)], NoEcho);
        var wet = SoundMaker.Render([new FeltLayer(0.5, 1500, 0)], new EchoRecipe(0.35, 1, 3.5));

        Assert.True(wet.Length > dry.Length);
    }

    [Fact]
    public void Render_twice_gives_the_same_samples()
    {
        IReadOnlyList<SoundLayer> layers = [new FeltLayer(0.5, 1500, 0)];
        var echo = new EchoRecipe(0.1, 0.1, 3.5);

        Assert.Equal(SoundMaker.Render(layers, echo), SoundMaker.Render(layers, echo));
    }

    [Fact]
    public void Layers_too_loud_together_are_refused()
    {
        var loud = new ToneLayer(false, 440, null, 0, 0.9, 1, 0);

        Assert.Throws<InvalidOperationException>(() => SoundMaker.Render([loud, loud], NoEcho));
    }
}
