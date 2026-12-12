using Godot;
using MergedCells.Core;

namespace MergedCells;

[GlobalClass]
public partial class PlayerLook : Resource
{
    [Export] public Color Color { get; set; } = new("#235e56");

    // Fractions of a square's side
    [Export] public float SideFraction { get; set; } = 0.56f;

    [Export] public float StrokeFraction { get; set; } = 0.1f;

    [Export] public float CornerFraction { get; set; } = 0.1f;

    // A bought look's shape (chunk 28): solid rather than an outline, and turned clockwise, as a diamond is
    [Export] public bool Filled { get; set; }

    [Export] public float TurnDegrees { get; set; }

    // A bought trail's shape (chunk 28b); the strip takes the look's side and corner, the others TrailWidth
    [Export] public TrailShape TrailShape { get; set; }

    [Export] public float TrailWidth { get; set; }

    [Export] public float TrailAlpha { get; set; } = 0.22f;

    [Export] public float TrailFadeSeconds { get; set; } = 0.3f;

    // The hint's ghost player and the faint track of its move
    [Export] public float HintAlpha { get; set; } = 0.45f;

    [Export] public float HintTrackAlpha { get; set; } = 0.14f;

    // The par route's move numbers, as fractions of a square's side: each a disc at the top right of its stop
    [Export] public float RouteDiscFraction { get; set; } = 0.21f;

    [Export] public float RouteOffsetFraction { get; set; } = 0.3f;

    [Export] public float RouteNumberFraction { get; set; } = 0.26f;

    [Export] public Color StartOutline { get; set; } = new(0.13725491f, 0.36862746f, 0.3372549f, 0.55f);

    // Fractions of a square's side
    [Export] public float StartSideFraction { get; set; } = 0.42f;

    [Export] public float StartOutlineWidth { get; set; } = 0.05f;

    [Export] public float StartDashFraction { get; set; } = 0.07f;
}
