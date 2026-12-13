using System.Text;
using MergedCells.Core;

namespace MergedCells.Curation;

// Makes the music's phrases from music.json
internal static class MusicCommand
{
    public static CommandResult Run(Workspace workspace, IReadOnlyList<string> args)
    {
        if (args.Count > 0)
        {
            return new CommandResult(CommandResult.UsageMistake, "music takes no arguments.\n\n" + Program.HelpText);
        }
        try
        {
            var file = MusicRecipes.Parse(File.ReadAllText(workspace.MusicFile));
            // All made before any is written, so a bad recipe leaves every file as it was
            var made = MusicPhrases.All.Zip(file.Phrases, (name, phrase) => (Name: name, Sides: Make(name, file, phrase))).ToArray();
            Directory.CreateDirectory(workspace.MusicFolder);
            var output = new StringBuilder();
            var total = 0L;
            foreach (var (name, (left, right)) in made)
            {
                var bytes = WavFile.Write(MusicMaker.SampleRate, left, right);
                File.WriteAllBytes(Path.Combine(workspace.MusicFolder, name + ".wav"), bytes);
                total += bytes.Length;
                var peak = left.Concat(right).Max(sample => Math.Abs((int)sample)) / 32768.0;
                output.Append($"{name,-16} {left.Length / (double)MusicMaker.SampleRate:0.00} s, peak {peak:0.00}\n");
            }
            return new CommandResult(
                CommandResult.Done,
                $"{output}Wrote {made.Length} phrases to {workspace.Relative(workspace.MusicFolder)}/, {total / 1024} KB in all. Import them with Godot next.\n");
        }
        catch (Exception problem) when (CampaignFiles.IsBadData(problem))
        {
            return new CommandResult(CommandResult.Refused, $"{problem.Message}\n");
        }
    }

    private static (short[] Left, short[] Right) Make(string name, MusicFile file, MusicPhrase phrase)
    {
        try
        {
            return MusicMaker.Render(file, phrase);
        }
        catch (InvalidOperationException problem)
        {
            throw new InvalidDataException($"{name}: {problem.Message}", problem);
        }
    }
}
