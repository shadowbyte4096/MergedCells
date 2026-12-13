using System.Text;

namespace MergedCells.Curation;

// The plainest WAV file: 16-bit PCM, its channels as long as each other
internal static class WavFile
{
    public static byte[] Write(short[] samples) => Write(SoundMaker.SampleRate, samples);

    public static byte[] Write(int sampleRate, params short[][] channels)
    {
        const short SampleBytes = 2;
        var length = channels[0].Length;
        var frameBytes = (short)(channels.Length * SampleBytes);
        var dataBytes = length * frameBytes;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII);
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels.Length);
        writer.Write(sampleRate);
        writer.Write(sampleRate * frameBytes);
        writer.Write(frameBytes);
        writer.Write((short)(8 * SampleBytes));
        writer.Write("data"u8);
        writer.Write(dataBytes);
        for (var i = 0; i < length; i++)
        {
            foreach (var channel in channels)
            {
                writer.Write(channel[i]);
            }
        }
        return stream.ToArray();
    }
}
