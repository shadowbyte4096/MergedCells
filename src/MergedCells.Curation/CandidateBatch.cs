using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using MergedCells.Core;

namespace MergedCells.Curation;

// What generate and concept share: climbing a batch in parallel, and writing its hits, run.json and the page into one
// folder of builds/candidates/
internal static class CandidateBatch
{
    // Candidate i climbs with seed N × 65536 + i, so batches with different seeds never share a climb
    private const ulong SeedStride = 65536;

    private static readonly Regex CandidateFile = new("^c[0-9]+\\.json$", RegexOptions.CultureInvariant);

    // Results are kept by index, so the batch never depends on thread timing
    public static (ClimbedMap?[] Results, TimeSpan Elapsed) Climb(MapClimber climber, int count, ulong seed, Func<int, ClimbRequest> request)
    {
        var results = new ClimbedMap?[count];
        var clock = Stopwatch.StartNew();
        Parallel.For(0, count, i => results[i] = climber.Climb(request(i), unchecked(seed * SeedStride + (ulong)i)));
        clock.Stop();
        return (results, clock.Elapsed);
    }

    // A folder under builds/candidates/, made if needed, with the .gdignore that keeps Godot from importing what's in it
    public static string Folder(Workspace workspace, string folderName)
    {
        var folder = Path.Combine(workspace.CandidatesFolder, folderName);
        Directory.CreateDirectory(folder);
        var gdignore = Path.Combine(workspace.CandidatesFolder, ".gdignore");
        if (!File.Exists(gdignore))
        {
            File.WriteAllText(gdignore, "");
        }
        return folder;
    }

    // The chapter's band whose score range holds the score; above every range the top band, below every range the lowest.
    // Ranges that overlap give the one starting highest
    public static string BandFor(int score, IReadOnlyDictionary<string, BandRecipe> bands)
    {
        var byStart = bands.OrderByDescending(pair => pair.Value.Target.MinScore).ThenBy(pair => pair.Key, StringComparer.Ordinal).ToArray();
        if (byStart.FirstOrDefault(pair => pair.Value.Target.MinScore <= score && score <= pair.Value.Target.MaxScore) is { Key: { } holding })
        {
            return holding;
        }
        return score > byStart.Max(pair => pair.Value.Target.MaxScore)
            ? byStart.OrderByDescending(pair => pair.Value.Target.MaxScore).ThenBy(pair => pair.Key, StringComparer.Ordinal).First().Key
            : byStart[^1].Key;
    }

    // Replaces only the folder's earlier candidates, page and run file; missHint says what to change when nothing hit. With
    // a floor (concept pages of a chapter that has one), a climb that missed the band but meets the floor is shown too,
    // labelled with the band its score reached, and the cards run hardest first
    public static CommandResult Write(
        Workspace workspace,
        string folderName,
        int chapter,
        string band,
        BandRecipe recipe,
        RecipeFile recipes,
        GameConfig config,
        ulong seed,
        (ClimbedMap?[] Results, TimeSpan Elapsed) batch,
        PageConcept? concept,
        DifficultyTarget? floor,
        string missHint)
    {
        var folder = Folder(workspace, folderName);
        foreach (var file in Directory.GetFiles(folder))
        {
            var name = Path.GetFileName(file);
            if (CandidateFile.IsMatch(name) || name is "index.html" or "run.json")
            {
                File.Delete(file);
            }
        }

        var climbs = batch.Results.Length;
        var width = climbs.ToString(CultureInfo.InvariantCulture).Length;
        var rater = new DifficultyRater(config.Difficulty);
        // The floor's reliance is measured here: the climb measured none when the band asked none. Ratings on big boards,
        // so worked out in parallel and kept by index
        var byKind = new IReadOnlyList<(TwistKind Kind, int Changes)>?[climbs];
        if (floor is not null)
        {
            Parallel.For(0, climbs, i =>
            {
                if (batch.Results[i] is { Distance: > 0 } missed)
                {
                    byKind[i] = TwistReliance.ByKind(missed.Map, missed.Metrics, rater);
                }
            });
        }
        var shown = Shown(batch.Results, floor, byKind, config.Difficulty.Caps);
        // A rating per trap and per pair, so only for the cards shown
        var checks = new TwistChecks[shown.Count];
        Parallel.For(0, shown.Count, k =>
        {
            var climbed = batch.Results[shown[k]]!;
            checks[k] = TwistChecks.Of(climbed.Map, climbed.Metrics, rater, byKind[shown[k]]);
        });

        var bands = recipes.Chapters[chapter].Bands;
        var candidates = new List<PageCandidate>();
        for (var k = 0; k < shown.Count; k++)
        {
            var i = shown[k];
            var climbed = batch.Results[i]!;
            var number = i + 1;
            var path = Path.Combine(folder, $"c{number.ToString(CultureInfo.InvariantCulture).PadLeft(width, '0')}.json");
            File.WriteAllText(path, LevelFile.Write(new Level(number, $"Candidate {number}", chapter, climbed.Map, climbed.Solution.Par!.Value)));
            var isHit = climbed.Distance == 0;
            var reached = BandFor(climbed.Score, bands);
            var oneStarExtraMoves = isHit ? recipe.OneStarExtraMoves : bands[reached].OneStarExtraMoves;
            var limits = oneStarExtraMoves is { } oneStar
                ? StarLimits.Reachable(climbed.Map, recipes.StarLimits.MinRoutes, recipes.StarLimits.MaxExtraMoves, oneStar)
                : null;
            // run.json names the aimed band, so a miss's line names the band it reached
            var promote = $"dotnet run --project src/MergedCells.Curation -c Release -- promote {workspace.Relative(path)} --name \"NAME\"" + (isHit ? "" : $" --band {reached}");
            candidates.Add(new PageCandidate(Path.GetFileName(path), climbed, limits, promote, checks[k], new PageReach(band, reached, isHit, oneStarExtraMoves)));
        }
        File.WriteAllText(Path.Combine(folder, "run.json"), new RunFile(chapter, band, seed, recipe.OneStarExtraMoves).Write());
        var page = Path.Combine(folder, "index.html");
        File.WriteAllText(
            page, CandidatePage.Write(chapter, band, recipe, seed, climbs, Shipped(workspace, config, chapter), candidates, concept, floor is not null));

        var hits = candidates.Count(candidate => candidate.Reach!.IsHit);
        var counts = floor is null
            ? $"{hits} of {climbs} climbs hit the target"
            : $"{hits} of {climbs} climbs hit the target; {candidates.Count - hits} more missed it but meet the chapter's floor";
        var next = candidates.Count == 0
            ? $"None hit the target{(floor is null ? "" : " or met the chapter's floor")}. Try another --seed, or {missHint}.\n"
            : "Next: open the page in a browser, then run the promote command under each pick, with its name.\n";
        return new CommandResult(
            CommandResult.Done,
            string.Create(
                CultureInfo.InvariantCulture,
                $"{counts}, in {batch.Elapsed.TotalSeconds:0.0} s.\nPage: {workspace.Relative(page)}\n{next}"));
    }

    // The climbs a page shows, by index: the hits and, with a floor, the misses that meet it (byKind holds each miss's
    // kinds then), hardest first with ties in climb order
    internal static IReadOnlyList<int> Shown(
        IReadOnlyList<ClimbedMap?> results,
        DifficultyTarget? floor,
        IReadOnlyList<IReadOnlyList<(TwistKind Kind, int Changes)>?> byKind,
        DifficultyCaps caps)
    {
        var shown = Enumerable.Range(0, results.Count).Where(i => results[i] is { } climbed
            && (climbed.Distance == 0
                || (floor is not null && TargetDistance.Of(floor, climbed.Metrics, climbed.Score, TwistReliance.Least(byKind[i]!), caps) == 0)));
        return floor is null ? shown.ToArray() : shown.OrderByDescending(i => results[i]!.Score).ThenBy(i => i).ToArray();
    }

    // The chapter's levels in play order, scored, for the page; none for a chapter chapters.json doesn't have yet
    private static IReadOnlyList<PageLevel> Shipped(Workspace workspace, GameConfig config, int chapterNumber)
    {
        var levels = Directory.GetFiles(workspace.LevelsFolder, "*.json").Select(path => LevelFile.Parse(File.ReadAllText(path))).ToArray();
        var campaign = Campaign.Parse(File.ReadAllText(workspace.ChaptersFile), levels);
        if (chapterNumber > campaign.Chapters.Count)
        {
            return [];
        }
        var rater = new DifficultyRater(config.Difficulty);
        return campaign.Chapters[chapterNumber - 1].Levels
            .Select(level => new PageLevel(level, rater.Score(rater.Measure(level.Map)!, DifficultyMode.Campaign)))
            .ToArray();
    }
}
