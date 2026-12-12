using System.Text;

namespace MergedCells.Curation;

// Makes the game's sound files from sounds.json
internal static class SoundsCommand
{
    public static CommandResult Run(Workspace workspace, IReadOnlyList<string> args)
    {
        if (args.Count > 0)
        {
            return new CommandResult(CommandResult.UsageMistake, "sounds takes no arguments.\n\n" + Program.HelpText);
        }
        try
        {
            var recipes = SoundRecipes.Parse(File.ReadAllText(workspace.SoundsFile));
            // All made before any is written, so a bad recipe leaves every file as it was
            var made = recipes.Sounds.Select(sound => (Name: sound.Key, Samples: Make(sound.Key, sound.Value, recipes.Echo))).ToArray();
            Directory.CreateDirectory(workspace.AudioFolder);
            var output = new StringBuilder();
            var total = 0L;
            foreach (var (name, samples) in made)
            {
                var bytes = WavFile.Write(samples);
                File.WriteAllBytes(Path.Combine(workspace.AudioFolder, name + ".wav"), bytes);
                total += bytes.Length;
                var peak = samples.Max(sample => Math.Abs((int)sample)) / 32768.0;
                output.Append($"{name,-16} {samples.Length / (double)SoundMaker.SampleRate:0.00} s, peak {peak:0.00}\n");
            }
            return new CommandResult(
                CommandResult.Done,
                $"{output}Wrote {made.Length} sounds to {workspace.Relative(workspace.AudioFolder)}/, {total / 1024} KB in all. Import them with Godot next.\n");
        }
        catch (Exception problem) when (CampaignFiles.IsBadData(problem))
        {
            return new CommandResult(CommandResult.Refused, $"{problem.Message}\n");
        }
    }

    private static short[] Make(string name, IReadOnlyList<SoundLayer> layers, EchoRecipe echo)
    {
        try
        {
            return SoundMaker.Render(layers, echo);
        }
        catch (InvalidOperationException problem)
        {
            throw new InvalidDataException($"{name}: {problem.Message}", problem);
        }
    }
}
