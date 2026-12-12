using System.Text;

namespace MergedCells.Curation;

// The plainest WAV file: 16-bit mono PCM
internal static class WavFile
{
    public static byte[] Write(short[] samples)
    {
        const short Channels = 1;
        const short SampleBytes = 2;
        var dataBytes = samples.Length * SampleBytes;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII);
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write(Channels);
        writer.Write(SoundMaker.SampleRate);
        writer.Write(SoundMaker.SampleRate * Channels * SampleBytes);
        writer.Write((short)(Channels * SampleBytes));
        writer.Write((short)(8 * SampleBytes));
        writer.Write("data"u8);
        writer.Write(dataBytes);
        foreach (var sample in samples)
        {
            writer.Write(sample);
        }
        return stream.ToArray();
    }
}
