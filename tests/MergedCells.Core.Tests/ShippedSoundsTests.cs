using System.Buffers.Binary;

namespace MergedCells.Core.Tests;

// Checks each file is a sound the game can play well, never which sound it is, so a recording can replace any of them
public class ShippedSoundsTests
{
    private const int Rate = 44100;

    public static TheoryData<string> Names => [.. Sounds.All];

    private static byte[] File(string name) => System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "audio", name + ".wav"));

    // The samples of the first data chunk, whatever other chunks an editor added
    private static int[] Samples(string name)
    {
        var bytes = File(name);
        for (var at = 12; ;)
        {
            var size = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at + 4));
            if (bytes.AsSpan(at, 4).SequenceEqual("data"u8))
            {
                return Enumerable.Range(0, size / 2).Select(i => (int)BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(at + 8 + 2 * i))).ToArray();
            }
            at += 8 + size + size % 2;
        }
    }

    private static int Peak(IEnumerable<int> samples) => samples.Max(Math.Abs);

    [Theory]
    [MemberData(nameof(Names))]
    public void Sound_is_16_bit_mono(string name)
    {
        var bytes = File(name);

        Assert.Equal((1, 1, Rate, 16), (
            BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(20)),
            BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(22)),
            BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(24)),
            BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(34))));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Sound_is_neither_silent_nor_clipped(string name)
    {
        Assert.InRange(Peak(Samples(name)) / 32768.0, 0.02, 0.98);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Sound_starts_at_once(string name)
    {
        var samples = Samples(name);
        var peak = Peak(samples);

        Assert.InRange(Array.FindIndex(samples, sample => Math.Abs(sample) > peak / 100), 0, Rate / 100);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Sound_ends_quietly(string name)
    {
        Assert.InRange(Peak(Samples(name).TakeLast(Rate / 200)), 0, 327);
    }
}
