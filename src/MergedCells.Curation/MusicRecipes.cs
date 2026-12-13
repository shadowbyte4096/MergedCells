using System.Text.Json;
using System.Text.Json.Serialization;
using MergedCells.Core;

namespace MergedCells.Curation;

// music.json beside the tool, read as strictly as sounds.json, its notes already turned into pitches
internal sealed record MusicFile(MusicEcho Echo, PadSound Pad, IReadOnlyList<TonePartial> Glass, double GlassStrength, IReadOnlyList<MusicPhrase> Phrases);

// Dry and Wet are the shares of the plain sound and its echo. Smooth takes the echo's highs off: 1 leaves them all
internal sealed record MusicEcho(double Seconds, double Dry, double Wet, double Power, double Smooth);

// A chord rises over RiseSeconds, or RisePart of its length if that's shorter, and starts to fall at HoldPart of it
internal sealed record PadSound(double Strength, double RiseSeconds, double RisePart, double HoldPart, IReadOnlyList<PadPartial> Partials);

internal sealed record PadPartial(double Times, double Strength, double Cents);

internal sealed record TonePartial(double Times, double Strength, double Seconds);

internal sealed record MusicPhrase(IReadOnlyList<PadChord> Pad, IReadOnlyList<GlassNote> Glass);

internal sealed record PadChord(IReadOnlyList<double> Pitches, double At, double Seconds);

internal sealed record GlassNote(double Pitch, double At);

internal static class MusicRecipes
{
    private const char ByteOrderMark = (char)0xFEFF;

    /// <summary>
    /// Throws <see cref="JsonException"/>, naming the problem, when a value is missing, null or out of range, a key is
    /// unknown or repeated, a note isn't one of the blocks' five, or there isn't a phrase for each of the game's files.
    /// </summary>
    public static MusicFile Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var text = json.TrimStart(ByteOrderMark);
        var file = JsonSerializer.Deserialize(text, MusicJsonContext.Default.MusicFileJson) ?? throw new JsonException("The music file is null.");
        JsonKeys.RejectDuplicates(text, "music file");

        var echo = file.Echo ?? throw Problem("echo", "is null");
        RequireAbove0(echo.Seconds, 10, "echo.seconds");
        RequireShare(echo.Dry, "echo.dry");
        RequireShare(echo.Wet, "echo.wet");
        RequireAbove0(echo.Power, 20, "echo.power");
        RequireAbove0(echo.Smooth, 1, "echo.smooth");

        var pad = file.Pad ?? throw Problem("pad", "is null");
        RequireAbove0(pad.Strength, 1, "pad.strength");
        RequireAbove0(pad.RiseSeconds, 60, "pad.riseSeconds");
        RequireAbove0(pad.RisePart, 1, "pad.risePart");
        Require(pad.HoldPart >= pad.RisePart && pad.HoldPart < 1, "pad.holdPart", "must be from risePart to below 1");
        Require(pad.Partials is { Count: > 0 }, "pad.partials", "needs at least one partial");
        foreach (var partial in pad.Partials!)
        {
            Require(partial is { Times: > 0 and <= 20, Strength: > 0 and <= 1, Cents: >= -100 and <= 100 }, "pad.partials", "need times up to 20 and strength up to 1, both above 0, and cents from -100 to 100");
        }

        var glass = file.Glass ?? throw Problem("glass", "is null");
        RequireAbove0(glass.Strength, 1, "glass.strength");
        Require(glass.Partials is { Count: > 0 }, "glass.partials", "needs at least one partial");
        foreach (var partial in glass.Partials!)
        {
            Require(partial is { Times: > 0 and <= 20, Strength: > 0 and <= 1, Seconds: > 0 and <= 10 }, "glass.partials", "need times up to 20, strength up to 1 and seconds up to 10, all above 0");
        }

        var phrases = file.Phrases ?? throw Problem("phrases", "is null");
        Require(phrases.Count == MusicPhrases.All.Count, "phrases", $"must hold {MusicPhrases.All.Count}, one for each of the game's files, not {phrases.Count}");
        return new MusicFile(
            new MusicEcho(echo.Seconds, echo.Dry, echo.Wet, echo.Power, echo.Smooth),
            new PadSound(pad.Strength, pad.RiseSeconds, pad.RisePart, pad.HoldPart, [.. pad.Partials!.Select(partial => new PadPartial(partial!.Times, partial.Strength, partial.Cents))]),
            [.. glass.Partials!.Select(partial => new TonePartial(partial!.Times, partial.Strength, partial.Seconds))],
            glass.Strength,
            [.. phrases.Select((phrase, index) => Phrase(phrase, $"phrases[{index}]"))]);
    }

    private static MusicPhrase Phrase(MusicPhraseJson? phrase, string path)
    {
        Require(phrase is { Pad: not null, Glass: not null }, path, "or its pad or glass is null");
        Require(phrase!.Pad!.Count + phrase.Glass!.Count > 0, path, "has no notes");
        return new MusicPhrase(
            [.. phrase.Pad.Select((chord, index) => Chord(chord, $"{path}.pad[{index}]"))],
            [.. phrase.Glass.Select((note, index) => Glass(note, $"{path}.glass[{index}]"))]);
    }

    private static PadChord Chord(PadChordJson? chord, string path)
    {
        Require(chord is not null, path, "is null");
        RequireTime(chord!.At, $"{path}.at");
        RequireAbove0(chord.Seconds, 60, $"{path}.seconds");
        return new PadChord([.. (chord.Notes ?? "").Split(' ').Select(note => Pitch(note, $"{path}.notes"))], chord.At, chord.Seconds);
    }

    private static GlassNote Glass(GlassNoteJson? note, string path)
    {
        Require(note is not null, path, "is null");
        RequireTime(note!.At, $"{path}.at");
        return new GlassNote(Pitch(note.Note, $"{path}.note"), note.At);
    }

    private static double Pitch(string? note, string path)
    {
        Require(note is { Length: 2 } && note[1] is >= '1' and <= '7', path, $"must be notes like G3, not \"{note}\"");
        // Semitones from A in the same octave
        var step = note![0] switch
        {
            'C' => -9,
            'D' => -7,
            'E' => -5,
            'G' => -2,
            'A' => 0,
            _ => throw Problem(path, $"must use only the blocks' notes, C D E G A, not \"{note}\""),
        };
        return 440 * Math.Pow(2, step / 12.0 + (note[1] - '4'));
    }

    private static void RequireAbove0(double value, double most, string path) => Require(value > 0 && value <= most, path, $"must be above 0 and at most {most}");

    private static void RequireShare(double value, string path) => Require(value is >= 0 and <= 1, path, "must be from 0 to 1");

    private static void RequireTime(double value, string path) => Require(value is >= 0 and <= 60, path, "must be from 0 to 60");

    private static void Require(bool met, string path, string problem)
    {
        if (!met)
        {
            throw Problem(path, problem);
        }
    }

    private static JsonException Problem(string path, string problem) => new($"The music file's \"{path}\" {problem}.");
}

internal sealed record MusicFileJson
{
    public required MusicEchoJson? Echo { get; init; }

    public required PadJson? Pad { get; init; }

    public required GlassJson? Glass { get; init; }

    public required List<MusicPhraseJson?>? Phrases { get; init; }
}

internal sealed record MusicEchoJson
{
    public required double Seconds { get; init; }

    public required double Dry { get; init; }

    public required double Wet { get; init; }

    public required double Power { get; init; }

    public required double Smooth { get; init; }
}

internal sealed record PadJson
{
    public required double Strength { get; init; }

    public required double RiseSeconds { get; init; }

    public required double RisePart { get; init; }

    public required double HoldPart { get; init; }

    public required List<PadPartialJson?>? Partials { get; init; }
}

internal sealed record PadPartialJson
{
    public required double Times { get; init; }

    public required double Strength { get; init; }

    public required double Cents { get; init; }
}

internal sealed record GlassJson
{
    public required double Strength { get; init; }

    public required List<PartialJson?>? Partials { get; init; }
}

internal sealed record MusicPhraseJson
{
    public required List<PadChordJson?>? Pad { get; init; }

    public required List<GlassNoteJson?>? Glass { get; init; }
}

internal sealed record PadChordJson
{
    public required string? Notes { get; init; }

    public required double At { get; init; }

    public required double Seconds { get; init; }
}

internal sealed record GlassNoteJson
{
    public required string? Note { get; init; }

    public required double At { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(MusicFileJson))]
internal partial class MusicJsonContext : JsonSerializerContext;
