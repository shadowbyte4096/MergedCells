using System;
using MergedCells.Core;

namespace MergedCells;

// A campaign level's hints: how many the player has left for it, using one, which is false when none could be, and what's
// offered at 0
public sealed record HintSource(Func<int> Left, Func<bool> Use, HintDeal Deal);

// One more hint for an ad or coins: what the sheet shows now, and what it does as it opens and when a button is pressed
public sealed record HintDeal(Func<HintOffer> Offer, Action Opened, Action Watch, Action Buy);
