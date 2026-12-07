namespace MergedCells.Core;

public enum PageTurn
{
    Back = -1,
    Stay = 0,
    Forward = 1,
}

// The page's width in viewport units, and whether there is a page before and after it
public readonly record struct PageEdges(float Width, bool HasBack, bool HasForward);

/// <summary>
/// Follows a sideways drag across a chapter's page and decides, when the finger lifts, whether the page turns. Until one
/// axis passes the threshold nothing follows, and a gesture that starts vertical never does, so scrolling and tapping
/// the tiles work as before. A second finger ends following until every finger lifts. Positions are in viewport units.
/// </summary>
public sealed class PageDrag
{
    private readonly float threshold;
    private readonly LevelSelectConfig config;
    private readonly HashSet<int> down = [];
    private int finger;
    private bool spoiled;
    private float startX;
    private float startY;
    private PageEdges edges;
    // The drag's recent positions: the newest, back to the last one at least flickSeconds older
    private readonly List<(double Seconds, float X)> samples = [];

    public PageDrag(float threshold, LevelSelectConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        this.threshold = threshold;
        this.config = config;
    }

    public bool Following { get; private set; }

    // The gesture passed the threshold vertically, so the page's scroll container has it; kept until the next press
    public bool Scrolled { get; private set; }

    // Any finger down, following or not
    public bool Touching => down.Count > 0;

    // How far the page is pulled from rest; negative shows the forward page. Kept at the lift's value until the next press
    public float Offset { get; private set; }

    public void Press(int finger, float x, float y, double seconds, PageEdges edges)
    {
        if (down.Count > 0)
        {
            down.Add(finger);
            spoiled = true;
            Following = false;
            Offset = 0;
            return;
        }

        down.Add(finger);
        this.finger = finger;
        this.edges = edges;
        spoiled = false;
        Scrolled = false;
        Following = false;
        Offset = 0;
        startX = x;
        startY = y;
        samples.Clear();
        samples.Add((seconds, x));
    }

    public void Drag(int finger, float x, float y, double seconds)
    {
        if (!down.Contains(finger) || finger != this.finger || spoiled || Scrolled)
        {
            return;
        }

        // Times are when events are handled, so a move and the lift handled together can be microseconds apart: the speed
        // is taken over at least flickSeconds of the drag, never from the last pair
        samples.Add((seconds, x));
        while (samples.Count > 1 && samples[1].Seconds <= seconds - config.FlickSeconds)
        {
            samples.RemoveAt(0);
        }

        var dx = x - startX;
        if (!Following)
        {
            var dy = y - startY;
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) < threshold)
            {
                return;
            }
            if (Math.Abs(dy) >= Math.Abs(dx))
            {
                Scrolled = true;
                return;
            }
            Following = true;
        }

        var pulled = Math.Sign(dx) * Math.Max(Math.Abs(dx) - threshold, 0);
        var neighbour = pulled < 0 ? edges.HasForward : edges.HasBack;
        Offset = neighbour ? pulled : pulled * config.EdgePercent / 100;
    }

    public PageTurn Release(int finger, float x, float y, double seconds)
    {
        if (!down.Contains(finger))
        {
            return PageTurn.Stay;
        }

        var turn = PageTurn.Stay;
        if (finger == this.finger && !spoiled)
        {
            Drag(finger, x, y, seconds);
            turn = Decide();
        }
        down.Remove(finger);
        Following = false;
        return turn;
    }

    public void Reset()
    {
        down.Clear();
        Following = false;
        Offset = 0;
    }

    private PageTurn Decide()
    {
        if (!Following)
        {
            return PageTurn.Stay;
        }
        var turnPoint = edges.Width * config.TurnPercent / 100;
        var (fromSeconds, fromX) = samples[0];
        var (toSeconds, toX) = samples[^1];
        var speed = toSeconds > fromSeconds ? (float)((toX - fromX) / (toSeconds - fromSeconds)) : 0;
        if (edges.HasForward && (Offset <= -turnPoint || (Offset < 0 && speed <= -config.FlickSpeed)))
        {
            return PageTurn.Forward;
        }
        if (edges.HasBack && (Offset >= turnPoint || (Offset > 0 && speed >= config.FlickSpeed)))
        {
            return PageTurn.Back;
        }
        return PageTurn.Stay;
    }
}
