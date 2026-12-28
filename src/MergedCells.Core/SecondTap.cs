namespace MergedCells.Core;

public enum TapResult
{
    Armed,
    TooSoon,
    Confirmed,
}

// "Tap again" on a button: the first press arms it and a second confirms. A second press too soon after the first counts
// for nothing, so a double tap can't confirm a warning nobody has read. nowMs: a clock that only moves forward
public sealed class SecondTap(double guardSeconds, Func<long>? nowMs = null)
{
    private readonly Func<long> nowMs = nowMs ?? (() => Environment.TickCount64);
    private long? armedAt;

    public TapResult Press()
    {
        if (armedAt is not { } at)
        {
            armedAt = nowMs();
            return TapResult.Armed;
        }
        if (nowMs() - at < guardSeconds * 1000)
        {
            return TapResult.TooSoon;
        }
        Disarm();
        return TapResult.Confirmed;
    }

    public void Disarm() => armedAt = null;
}
