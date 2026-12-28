using System;

namespace MergedCells;

// A sheet that can wait on a call to the library: outcome is polled each frame until it gives the sentence that says how it
// went. A screen takes a call still waiting when its sheet closes (see UnseenCalls)
public abstract partial class CallSheet : EditorSheet
{
    private Func<string> waiting;

    protected bool IsWaiting => waiting is not null;

    protected void Wait(Func<string> outcome) => waiting = outcome;

    // The call under way, which the sheet then forgets, or null
    public Func<string> TakeWaiting()
    {
        var taken = waiting;
        waiting = null;
        return taken;
    }

    public override void _Process(double delta)
    {
        if (waiting?.Invoke() is not { } sentence)
        {
            return;
        }
        waiting = null;
        OnAnswered(sentence);
    }

    protected abstract void OnAnswered(string sentence);
}
