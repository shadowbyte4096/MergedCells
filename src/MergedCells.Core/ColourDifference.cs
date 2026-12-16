namespace MergedCells.Core;

public readonly record struct Lab(double L, double A, double B);

/// <summary>How far apart two colours look: CIEDE2000, in CIELAB under D65.</summary>
public static class ColourDifference
{
    public static double Ciede2000(Rgb a, Rgb b) => Ciede2000(ToLab(a), ToLab(b));

    public static Lab ToLab(Rgb colour)
    {
        var r = Srgb.ToLinear(colour.R);
        var g = Srgb.ToLinear(colour.G);
        var b = Srgb.ToLinear(colour.B);
        var x = (0.4124564 * r + 0.3575761 * g + 0.1804375 * b) / 0.95047;
        var y = 0.2126729 * r + 0.7151522 * g + 0.0721750 * b;
        var z = (0.0193339 * r + 0.1191920 * g + 0.9503041 * b) / 1.08883;
        var fx = F(x);
        var fy = F(y);
        var fz = F(z);
        return new Lab(116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz));
    }

    public static double Ciede2000(Lab first, Lab second)
    {
        var c1 = Math.Sqrt(first.A * first.A + first.B * first.B);
        var c2 = Math.Sqrt(second.A * second.A + second.B * second.B);
        var meanC = (c1 + c2) / 2;
        var g = 0.5 * (1 - Math.Sqrt(Math.Pow(meanC, 7) / (Math.Pow(meanC, 7) + Math.Pow(25, 7))));
        var a1 = (1 + g) * first.A;
        var a2 = (1 + g) * second.A;
        var cp1 = Math.Sqrt(a1 * a1 + first.B * first.B);
        var cp2 = Math.Sqrt(a2 * a2 + second.B * second.B);
        var hp1 = Hue(first.B, a1);
        var hp2 = Hue(second.B, a2);

        var deltaL = second.L - first.L;
        var deltaC = cp2 - cp1;
        double deltaHue;
        if (cp1 * cp2 == 0)
        {
            deltaHue = 0;
        }
        else if (Math.Abs(hp2 - hp1) <= 180)
        {
            deltaHue = hp2 - hp1;
        }
        else
        {
            deltaHue = hp2 - hp1 > 180 ? hp2 - hp1 - 360 : hp2 - hp1 + 360;
        }
        var deltaH = 2 * Math.Sqrt(cp1 * cp2) * Math.Sin(Radians(deltaHue / 2));

        var meanL = (first.L + second.L) / 2;
        var meanCp = (cp1 + cp2) / 2;
        double meanHue;
        if (cp1 * cp2 == 0)
        {
            meanHue = hp1 + hp2;
        }
        else if (Math.Abs(hp1 - hp2) <= 180)
        {
            meanHue = (hp1 + hp2) / 2;
        }
        else
        {
            meanHue = hp1 + hp2 < 360 ? (hp1 + hp2 + 360) / 2 : (hp1 + hp2 - 360) / 2;
        }
        var t = 1 - 0.17 * Math.Cos(Radians(meanHue - 30)) + 0.24 * Math.Cos(Radians(2 * meanHue))
            + 0.32 * Math.Cos(Radians(3 * meanHue + 6)) - 0.20 * Math.Cos(Radians(4 * meanHue - 63));
        var deltaTheta = 30 * Math.Exp(-Math.Pow((meanHue - 275) / 25, 2));
        var rc = 2 * Math.Sqrt(Math.Pow(meanCp, 7) / (Math.Pow(meanCp, 7) + Math.Pow(25, 7)));
        var lightOffset = Math.Pow(meanL - 50, 2);
        var sl = 1 + 0.015 * lightOffset / Math.Sqrt(20 + lightOffset);
        var sc = 1 + 0.045 * meanCp;
        var sh = 1 + 0.015 * meanCp * t;
        var rt = -Math.Sin(Radians(2 * deltaTheta)) * rc;

        var l = deltaL / sl;
        var c = deltaC / sc;
        var h = deltaH / sh;
        return Math.Sqrt(l * l + c * c + h * h + rt * c * h);
    }

    private static double F(double value) =>
        value > 216.0 / 24389 ? Math.Cbrt(value) : (24389.0 / 27 * value + 16) / 116;

    private static double Hue(double b, double a)
    {
        if (b == 0 && a == 0)
        {
            return 0;
        }
        var degrees = Math.Atan2(b, a) * 180 / Math.PI;
        return degrees < 0 ? degrees + 360 : degrees;
    }

    private static double Radians(double degrees) => degrees * Math.PI / 180;
}
