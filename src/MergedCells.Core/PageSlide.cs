namespace MergedCells.Core;

// A page's slide into place after the finger lifts, easing to a stop
public sealed class PageSlide(float from, float to, double seconds)
{
    public float To => to;

    public float At(double elapsed)
    {
        if (elapsed >= seconds)
        {
            return to;
        }
        var left = 1 - Math.Max(elapsed, 0) / seconds;
        return from + (to - from) * (float)(1 - left * left * left);
    }

    public bool IsDone(double elapsed) => elapsed >= seconds;
}
