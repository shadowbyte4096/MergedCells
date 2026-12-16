namespace MergedCells.Core;

/// <summary>Whether animations are skipped: the player's own choice once made, the phone's "Remove animations" until then.</summary>
public static class MotionChoice
{
    public static bool Reduced(bool? saved, bool phoneRemovesAnimations) => saved ?? phoneRemovesAnimations;
}
