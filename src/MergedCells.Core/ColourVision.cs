namespace MergedCells.Core;

public enum ColourDeficiency
{
    Protanopia,
    Deuteranopia,
    Tritanopia,
}

/// <summary>
/// How a colour looks to someone with no red, green or blue cones: Machado, Oliveira and Fernandes' (2009) matrices at full
/// severity, applied in linear RGB.
/// </summary>
public static class ColourVision
{
    private static readonly double[,] Protanopia =
    {
        { 0.152286, 1.052583, -0.204868 },
        { 0.114503, 0.786281, 0.099216 },
        { -0.003882, -0.048116, 1.051998 },
    };

    private static readonly double[,] Deuteranopia =
    {
        { 0.367322, 0.860646, -0.227968 },
        { 0.280085, 0.672501, 0.047413 },
        { -0.011820, 0.042940, 0.968881 },
    };

    private static readonly double[,] Tritanopia =
    {
        { 1.255528, -0.076749, -0.178779 },
        { -0.078411, 0.930809, 0.147602 },
        { 0.004733, 0.691367, 0.303900 },
    };

    public static Rgb Simulate(Rgb colour, ColourDeficiency kind)
    {
        var matrix = kind switch
        {
            ColourDeficiency.Protanopia => Protanopia,
            ColourDeficiency.Deuteranopia => Deuteranopia,
            ColourDeficiency.Tritanopia => Tritanopia,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a colour deficiency."),
        };
        double[] linear = [Srgb.ToLinear(colour.R), Srgb.ToLinear(colour.G), Srgb.ToLinear(colour.B)];
        var channels = new byte[3];
        for (var row = 0; row < 3; row++)
        {
            channels[row] = Srgb.FromLinear(matrix[row, 0] * linear[0] + matrix[row, 1] * linear[1] + matrix[row, 2] * linear[2]);
        }
        return new Rgb(channels[0], channels[1], channels[2]);
    }
}

internal static class Srgb
{
    public static double ToLinear(byte channel)
    {
        var value = channel / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    public static byte FromLinear(double linear)
    {
        var clamped = Math.Clamp(linear, 0, 1);
        var value = clamped <= 0.0031308 ? clamped * 12.92 : 1.055 * Math.Pow(clamped, 1 / 2.4) - 0.055;
        return (byte)Math.Round(value * 255, MidpointRounding.AwayFromZero);
    }
}
