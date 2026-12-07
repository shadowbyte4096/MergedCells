using System.Globalization;
using System.Text;
using MergedCells.Core;

namespace MergedCells.Curation;

// code <share code> --chapter <n>: turns a level someone sent or published into a level file under
// builds/candidates/codes/, ready for promote, after checking it against the rules every shipped level keeps
internal static class CodeCommand
{
    public const string Usage = "Usage: code <share code> --chapter <n>\n";

    public static CommandResult Run(Workspace workspace, IReadOnlyList<string> args)
    {
        string text;
        int chapterNumber;
        try
        {
            var arguments = Arguments.Parse(args, "--chapter");
            if (arguments.Positional.Count != 1)
            {
                throw new UsageException("code needs one share code (quote it if it sits in a longer message).");
            }
            text = arguments.Positional[0];
            chapterNumber = Arguments.Whole(
                arguments.Option("--chapter") ?? throw new UsageException("code needs the --chapter the level is for."), "--chapter", 1);
        }
        catch (UsageException mistake)
        {
            return new CommandResult(CommandResult.UsageMistake, $"{mistake.Message}\n{Usage}");
        }

        try
        {
            return Read(workspace, text, chapterNumber);
        }
        catch (Exception problem) when (CampaignFiles.IsBadData(problem))
        {
            return Refuse($"{problem.Message}\nNothing was written.");
        }
    }

    private static CommandResult Read(Workspace workspace, string text, int chapterNumber)
    {
        var read = ShareCode.Read(text);
        if (read.Level is not { } custom)
        {
            return Refuse(read.Problem switch
            {
                ShareCodeProblem.NewerGame => "The share code is from a newer version of the game than this tool reads.",
                ShareCodeProblem.Damaged => "The share code is damaged: check it was copied whole.",
                _ => "There's no share code in that text: codes start with MC1-.",
            });
        }
        var recipes = Recipes.Parse(File.ReadAllText(workspace.RecipesFile));
        var config = GameConfig.Parse(File.ReadAllText(workspace.ConfigFile));
        if (!recipes.Chapters.TryGetValue(chapterNumber, out var chapter))
        {
            return Refuse($"recipes.json has no chapter {chapterNumber}. It has chapters {string.Join(", ", recipes.Chapters.Keys.Order())}.");
        }

        var map = custom.Map;
        var solution = Solver.Solve(map);
        if (solution.Par is not { } par)
        {
            return Refuse($"\"{custom.Name}\" can't be won, so it can't ship.");
        }
        if (solution.LoopingSlides > 0)
        {
            return Refuse($"A slide on \"{custom.Name}\" loops for ever, which no shipped level may have.");
        }
        if (solution.DeadEnds > 0)
        {
            return Refuse($"\"{custom.Name}\" has {Plural(solution.DeadEnds, "dead end")}, which no shipped level may have.");
        }

        var rater = new DifficultyRater(config.Difficulty);
        var metrics = rater.Measure(map)!;
        var byKind = TwistReliance.ByKind(map, metrics, rater);
        var idle = byKind.Where(entry => entry.Changes == 0).Select(entry => CandidatePage.KindWord(entry.Kind)).ToArray();
        if (idle.Length > 0)
        {
            return Refuse(
                $"\"{custom.Name}\": taking off its {string.Join(" or its ", idle)} changes none of par, decoys, brute force or away moves, and every kind of twist on a shipped level must matter.");
        }
        var score = rater.Score(metrics, DifficultyMode.Campaign);
        var band = CandidateBatch.BandFor(score, chapter.Bands);

        var path = Path.Combine(CandidateBatch.Folder(workspace, "codes"), CampaignFiles.FileNameFor(custom.Name));
        File.WriteAllText(path, LevelFile.Write(new Level(1, custom.Name, chapterNumber, map, par)));

        var output = new StringBuilder()
            .Append(CultureInfo.InvariantCulture, $"Read \"{custom.Name}\": {map.Rows}×{map.Columns}, par {par}, score {score}, so band {band} in chapter {chapterNumber}.\n")
            .Append(byKind.Count == 0 ? "No twists.\n" : $"Each kind: {CandidatePage.EachKind(byKind)}.\n")
            .Append($"Wrote {workspace.Relative(path)}.\n")
            .Append($"Next: dotnet run --project src/MergedCells.Curation -c Release -- promote {workspace.Relative(path)} --name \"{custom.Name}\" --band {band}\n");
        return new CommandResult(CommandResult.Done, output.ToString());
    }

    private static string Plural(int count, string word) =>
        string.Create(CultureInfo.InvariantCulture, $"{count} {word}{(count == 1 ? "" : "s")}");

    private static CommandResult Refuse(string message) => new(CommandResult.Refused, message + "\n");
}
