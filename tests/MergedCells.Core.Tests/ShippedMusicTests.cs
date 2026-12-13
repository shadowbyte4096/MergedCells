using System.Buffers.Binary;

namespace MergedCells.Core.Tests;

// Checks each phrase is a file the game can play well, never which music it is, so a recording can replace any of them
public class ShippedMusicTests
{
    public static TheoryData<string> Names => [.. MusicPhrases.All];

    private static byte[] File(string name) => System.IO.File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "audio", "music", name + ".wav"));

    private static int Channels(byte[] bytes) => BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(22));

    private static int Rate(byte[] bytes) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(24));

    // The samples of the first data chunk, whatever other chunks an editor added
    private static int[] Samples(byte[] bytes)
    {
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

    [Theory]
    [MemberData(nameof(Names))]
    public void Phrase_is_16_bit(string name)
    {
        Assert.Equal(16, BinaryPrimitives.ReadInt16LittleEndian(File(name).AsSpan(34)));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Phrase_has_enough_samples_a_second(string name)
    {
        Assert.InRange(Rate(File(name)), 22050, 48000);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Phrase_is_neither_silent_nor_clipped(string name)
    {
        Assert.InRange(Samples(File(name)).Max(Math.Abs) / 32768.0, 0.02, 0.98);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Phrase_ends_quietly(string name)
    {
        var bytes = File(name);

        Assert.InRange(Samples(bytes).TakeLast(Rate(bytes) / 200 * Channels(bytes)).Max(Math.Abs), 0, 327);
    }
}
