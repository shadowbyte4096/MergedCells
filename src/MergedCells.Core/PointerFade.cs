namespace MergedCells.Core;

// An off-screen pointer's opacity, moving toward shown or hidden at a steady rate
public sealed class PointerFade
{
    private readonly double seconds;

    public PointerFade(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0)
        {
            throw new ArgumentOutOfRangeException("camera.pointerFadeSeconds", seconds, "Must be above 0 and finite.");
        }
        this.seconds = seconds;
    }

    public float Alpha { get; private set; }

    // Returns whether the opacity changed, so a caller redraws only then
    public bool Step(bool shown, double delta)
    {
        var step = delta / seconds;
        var next = (float)(shown ? Math.Min(1, Alpha + step) : Math.Max(0, Alpha - step));
        var changed = next != Alpha;
        Alpha = next;
        return changed;
    }

    // For a new map: no fade out
    public void HideAtOnce() => Alpha = 0;

    // Reduced motion: where the fade would end, at once. Returns whether the opacity changed, as Step does
    public bool Snap(bool shown)
    {
        var next = shown ? 1f : 0f;
        var changed = next != Alpha;
        Alpha = next;
        return changed;
    }
}
