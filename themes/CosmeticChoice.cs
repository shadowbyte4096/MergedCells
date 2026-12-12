using MergedCells.Core;

namespace MergedCells;

// Everything the player wears, as catalogue items, and the "Background in the gaps" setting
public sealed record CosmeticChoice(
    CosmeticTheme Theme, CosmeticLook Look, CosmeticTrail Trail, CosmeticWalls Walls, CosmeticBackground Background, bool InGaps);
