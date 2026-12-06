using System.Globalization;
using System.Text;
using MergedCells.Core;

namespace MergedCells.Curation;

// Prints every campaign level's numbers from an export of the server's play records, chapter by chapter
internal static class MeasureCommand
{
    public const string Usage = "Usage: measure <export file>\n";

    public const string ExportQuery =
        "supabase db query --remote --read-only --output-format json \"select record::text as record from game.play_records\" > builds/play-records.json";

    private const string None = "–";

    public static CommandResult Run(Workspace workspace, IReadOnlyList<string> args)
    {
        string file;
        try
        {
            var arguments = Arguments.Parse(args);
            if (arguments.Positional.Count != 1)
            {
                throw new UsageException("measure needs one export file.");
            }
            file = Path.GetFullPath(arguments.Positional[0]);
        }
        catch (UsageException mistake)
        {
            return new CommandResult(CommandResult.UsageMistake, $"{mistake.Message}\n{Usage}");
        }

        Campaign campaign;
        try
        {
            campaign = CampaignFiles.Load(workspace).Campaign;
        }
        catch (Exception problem) when (CampaignFiles.IsBadData(problem))
        {
            return new CommandResult(CommandResult.Refused, $"{problem.Message}\n");
        }
        PlayRecordExport export;
        try
        {
            export = PlayRecordExport.Parse(File.ReadAllText(file));
        }
        catch (Exception problem) when (CampaignFiles.IsBadData(problem))
        {
            return new CommandResult(CommandResult.Refused, $"{problem.Message}\nExport the play records with:\n  {ExportQuery}\n");
        }
        return new CommandResult(CommandResult.Done, Write(LevelMeasures.Of(campaign, export.Records), export));
    }

    private static string Write(MeasureReport report, PlayRecordExport export)
    {
        var culture = CultureInfo.InvariantCulture;
        var text = new StringBuilder();
        text.Append(culture, $"{export.Records.Count + export.Unreadable} records: {report.Matched} campaign visits on current levels by {Count(report.Players, "player")}, ")
            .Append(culture, $"{report.OtherModes} in other modes, {report.Gone} on layouts no longer in the game, {export.Unreadable} that didn't read. ")
            .Append(culture, $"{Count(report.SeenBefore, "player-level")} left out (beaten before recording).\n")
            .Append("Pace: each winner's time to the first win against their usual time, median over winners (1.00 is usual). ")
            .Append("By pace: rank in the chapter, 1 quickest. Restarts (by hand), undos, catches and over par: medians over winners. ")
            .Append("Left: visits that ended without a win.\n");

        var nameWidth = Math.Max(4, report.Chapters.SelectMany(chapter => chapter.Levels).Select(row => row.Level.Name.Length).DefaultIfEmpty().Max());
        foreach (var chapter in report.Chapters)
        {
            text.Append(culture, $"\nChapter {chapter.Chapter.Number} · {chapter.Chapter.Name}\n")
                .Append(culture, $"{"#",3} {"ID",5} {"Name".PadRight(nameWidth)} {"Players",7} {"Won",4} {"Pace",5} {"By pace",7} ")
                .Append(culture, $"{"Restarts",8} {"Undos",6} {"Catches",7} {"Over par",8} {"Left",4}\n");
            foreach (var row in chapter.Levels)
            {
                text.Append(culture, $"{row.Place,3} {row.Level.Id,5} {row.Level.Name.PadRight(nameWidth)} {row.Players,7} {row.Won,4} {Number(row.Pace, "0.00"),5} ")
                    .Append(culture, $"{row.PaceRank?.ToString(culture) ?? None,7} {Number(row.Restarts, "0.0"),8} {Number(row.Undos, "0.0"),6} ")
                    .Append(culture, $"{Number(row.Catches, "0.0"),7} {Number(row.OverPar, "0.0"),8} {row.Left,4}\n");
            }
        }
        return text.ToString();
    }

    private static string Number(double? value, string format) => value?.ToString(format, CultureInfo.InvariantCulture) ?? None;

    private static string Count(int count, string noun) => string.Create(CultureInfo.InvariantCulture, $"{count} {noun}{(count == 1 ? "" : "s")}");
}
