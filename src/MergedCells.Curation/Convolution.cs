using System.Numerics;

namespace MergedCells.Curation;

// A sound played in a room, through a Fourier transform: adding up a long echo sample by sample takes minutes
internal static class Convolution
{
    public static double[] Of(double[] sound, double[] room)
    {
        var length = sound.Length + room.Length - 1;
        var size = (int)BitOperations.RoundUpToPowerOf2((uint)length);
        var a = Padded(sound, size);
        var b = Padded(room, size);
        Transform(a, inverse: false);
        Transform(b, inverse: false);
        for (var i = 0; i < size; i++)
        {
            a[i] *= b[i];
        }
        Transform(a, inverse: true);
        var result = new double[length];
        for (var i = 0; i < length; i++)
        {
            result[i] = a[i].Real / size;
        }
        return result;
    }

    private static Complex[] Padded(double[] values, int size)
    {
        var padded = new Complex[size];
        for (var i = 0; i < values.Length; i++)
        {
            padded[i] = values[i];
        }
        return padded;
    }

    // Radix 2, in place. The size is a power of two
    private static void Transform(Complex[] values, bool inverse)
    {
        var size = values.Length;
        for (int i = 1, j = 0; i < size; i++)
        {
            var bit = size >> 1;
            for (; (j & bit) != 0; bit >>= 1)
            {
                j ^= bit;
            }
            j ^= bit;
            if (i < j)
            {
                (values[i], values[j]) = (values[j], values[i]);
            }
        }
        for (var half = 1; half < size; half *= 2)
        {
            var turns = new Complex[half];
            for (var i = 0; i < half; i++)
            {
                turns[i] = Complex.FromPolarCoordinates(1, (inverse ? Math.PI : -Math.PI) * i / half);
            }
            for (var start = 0; start < size; start += 2 * half)
            {
                for (var i = 0; i < half; i++)
                {
                    var odd = values[start + i + half] * turns[i];
                    values[start + i + half] = values[start + i] - odd;
                    values[start + i] += odd;
                }
            }
        }
    }
}
