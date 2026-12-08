using System;

namespace MergedCells;

// A campaign level's hints: how many its chapter has left, and using one, which is false when none could be
public sealed record HintSource(Func<int> Left, Func<bool> Use);
