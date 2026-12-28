using System;
using System.Collections.Generic;

namespace MergedCells;

// Calls whose sheet closed before the answer. The screen polls them each frame and shows each answer itself
public sealed class UnseenCalls
{
    private readonly List<(string Name, Func<string> Outcome, Action Answered)> calls = [];

    public bool Any => calls.Count > 0;

    // Takes the call the sheet is waiting on, if any. answered: run when its answer comes
    public void Take(CallSheet sheet, string levelName, Action answered = null)
    {
        if (sheet.TakeWaiting() is { } outcome)
        {
            calls.Add((levelName, outcome, answered));
        }
    }

    // One answer's sentence, naming its level, or null while none has come
    public string Poll()
    {
        foreach (var call in calls)
        {
            if (call.Outcome() is { } sentence)
            {
                calls.Remove(call);
                call.Answered?.Invoke();
                return $"{call.Name}: {sentence}";
            }
        }
        return null;
    }
}
