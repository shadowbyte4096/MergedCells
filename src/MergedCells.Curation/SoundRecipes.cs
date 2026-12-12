using System.Text.Json;
using System.Text.Json.Serialization;
using MergedCells.Core;

namespace MergedCells.Curation;

// sounds.json beside the tool, read as strictly as recipes.json, its instruments already played out into tones and felt taps
internal sealed record SoundFile(EchoRecipe Echo, IReadOnlyDictionary<string, IReadOnlyList<SoundLayer>> Sounds);

// Power is how fast the echo dies away: noise times (1 - progress) to this power
internal sealed record EchoRecipe(double Seconds, double Strength, double Power);

// At is when the layer starts, in seconds
internal abstract record SoundLayer(double Strength, double At);

// Glides from Pitch to To over Glide seconds when To is given, and dies away over Seconds
internal sealed record ToneLayer(bool Triangle, double Pitch, double? To, double Glide, double Strength, double Seconds, double At)
    : SoundLayer(Strength, At);

// A soft tap: a moment of noise with the highs above Cutoff taken off
internal sealed record FeltLayer(double Strength, double Cutoff, double At) : SoundLayer(Strength, At);

internal static class SoundRecipes
{
    private const char ByteOrderMark = (char)0xFEFF;

    /// <summary>
    /// Throws <see cref="JsonException"/>, naming the problem, when a value is missing, null or out of range, a key is
    /// unknown or repeated, or the sounds aren't exactly the ones the game names.
    /// </summary>
    public static SoundFile Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var text = json.TrimStart(ByteOrderMark);
        var file = JsonSerializer.Deserialize(text, SoundJsonContext.Default.SoundFileJson) ?? throw new JsonException("The sound file is null.");
        JsonKeys.RejectDuplicates(text, "sound file");

        var echo = file.Echo ?? throw Problem("echo", "is null");
        Require(echo.Seconds is > 0 and <= 5, "echo.seconds", "must be above 0 and at most 5");
        Require(echo.Strength is >= 0 and <= 1, "echo.strength", "must be from 0 to 1");
        Require(echo.Power is > 0 and <= 20, "echo.power", "must be above 0 and at most 20");
        var instruments = file.Instruments ?? throw Problem("instruments", "is null");
        foreach (var (name, instrument) in instruments)
        {
            CheckInstrument(instrument, $"instruments.{name}");
        }
        var given = file.Sounds ?? throw Problem("sounds", "is null");
        foreach (var name in given.Keys)
        {
            Require(Core.Sounds.All.Contains(name), $"sounds.{name}", "isn't a sound the game plays");
        }
        var sounds = new Dictionary<string, IReadOnlyList<SoundLayer>>(StringComparer.Ordinal);
        foreach (var name in Core.Sounds.All)
        {
            var path = $"sounds.{name}";
            var layers = given.GetValueOrDefault(name);
            Require(layers is { Count: > 0 }, path, "is missing or has no layers");
            sounds[name] = layers!.SelectMany((layer, index) => Layers(layer, instruments, $"{path}[{index}]")).ToArray();
        }
        return new SoundFile(new EchoRecipe(echo.Seconds, echo.Strength, echo.Power), sounds);
    }

    private static void CheckInstrument(InstrumentJson? instrument, string path)
    {
        Require(instrument?.Partials is { Count: > 0 }, path, "needs at least one partial");
        foreach (var partial in instrument!.Partials!)
        {
            Require(partial is { Times: > 0 and <= 20, Strength: > 0 and <= 1, Seconds: > 0 and <= 5 }, $"{path}.partials", "need times up to 20, strength up to 1 and seconds up to 5, all above 0");
        }
        Require(instrument.Felt is null or { Strength: > 0 and <= 1, Cutoff: >= 20 and <= 20000 }, $"{path}.felt", "needs a strength up to 1 and a cutoff from 20 to 20000");
    }

    private static IEnumerable<SoundLayer> Layers(LayerJson? layer, IReadOnlyDictionary<string, InstrumentJson> instruments, string path)
    {
        if (layer is null)
        {
            throw Problem(path, "is null");
        }
        Require((layer.Play is null ? 0 : 1) + (layer.Tone is null ? 0 : 1) + (layer.Felt is null ? 0 : 1) == 1, path, "must have exactly one of play, tone and felt");
        Require(layer.At is >= 0 and <= 10, $"{path}.at", "must be from 0 to 10");
        if (layer.Felt is { } felt)
        {
            Require(felt is > 0 and <= 1, $"{path}.felt", "must be above 0 and at most 1");
            Require(layer.Cutoff is >= 20 and <= 20000, $"{path}.cutoff", "must be from 20 to 20000");
            Require(layer is { Pitch: null, To: null, Glide: null, Strength: null, Seconds: null, Ring: null }, path, "is a felt tap, which takes only a cutoff and at");
            return [new FeltLayer(felt, layer.Cutoff!.Value, layer.At)];
        }

        Require(layer.Pitch is >= 20 and <= 20000, $"{path}.pitch", "must be from 20 to 20000");
        Require(layer.Strength is > 0 and <= 1, $"{path}.strength", "must be above 0 and at most 1");
        Require(layer.Cutoff is null, $"{path}.cutoff", "is only for a felt tap");
        var pitch = layer.Pitch!.Value;
        var strength = layer.Strength!.Value;
        if (layer.Tone is { } shape)
        {
            Require(shape is "sine" or "triangle", $"{path}.tone", "must be sine or triangle");
            Require(layer.Seconds is > 0 and <= 5, $"{path}.seconds", "must be above 0 and at most 5");
            Require(layer.To is null == layer.Glide is null, path, "needs both to and glide, or neither");
            Require(layer.To is null or (>= 20 and <= 20000), $"{path}.to", "must be from 20 to 20000");
            Require(layer.Glide is null or (> 0 and <= 5), $"{path}.glide", "must be above 0 and at most 5");
            Require(layer.Ring is null, $"{path}.ring", "is only for an instrument");
            return [new ToneLayer(shape == "triangle", pitch, layer.To, layer.Glide ?? 0, strength, layer.Seconds!.Value, layer.At)];
        }

        Require(instruments.ContainsKey(layer.Play!), $"{path}.play", $"names an instrument that isn't there, \"{layer.Play}\"");
        Require(layer.Ring is null or (> 0 and <= 5), $"{path}.ring", "must be above 0 and at most 5");
        Require(layer is { To: null, Glide: null, Seconds: null }, path, "plays an instrument, which takes no to, glide or seconds");
        var instrument = instruments[layer.Play!];
        var played = instrument.Partials!
            .Select((partial, index) => (SoundLayer)new ToneLayer(
                false, pitch * partial.Times, null, 0, strength * partial.Strength, index == 0 ? layer.Ring ?? partial.Seconds : partial.Seconds, layer.At))
            .ToList();
        if (instrument.Felt is { } tap)
        {
            played.Add(new FeltLayer(strength * tap.Strength, tap.Cutoff, layer.At));
        }
        return played;
    }

    private static void Require(bool met, string path, string problem)
    {
        if (!met)
        {
            throw Problem(path, problem);
        }
    }

    private static JsonException Problem(string path, string problem) => new($"The sound file's \"{path}\" {problem}.");
}

internal sealed record SoundFileJson
{
    public required EchoJson? Echo { get; init; }

    public required Dictionary<string, InstrumentJson>? Instruments { get; init; }

    public required Dictionary<string, List<LayerJson>>? Sounds { get; init; }
}

internal sealed record EchoJson
{
    public required double Seconds { get; init; }

    public required double Strength { get; init; }

    public required double Power { get; init; }
}

// Each partial is a tone at Times the note's pitch; the felt is the mallet landing
internal sealed record InstrumentJson
{
    public required List<PartialJson>? Partials { get; init; }

    public FeltJson? Felt { get; init; }
}

internal sealed record PartialJson
{
    public required double Times { get; init; }

    public required double Strength { get; init; }

    public required double Seconds { get; init; }
}

internal sealed record FeltJson
{
    public required double Strength { get; init; }

    public required double Cutoff { get; init; }
}

// One of three kinds, by which of Play (an instrument), Tone (a shape) and Felt (a strength) it has
internal sealed record LayerJson
{
    public string? Play { get; init; }

    public string? Tone { get; init; }

    public double? Felt { get; init; }

    public double? Pitch { get; init; }

    public double? To { get; init; }

    public double? Glide { get; init; }

    public double? Strength { get; init; }

    public double? Seconds { get; init; }

    // Replaces an instrument's first partial's seconds
    public double? Ring { get; init; }

    public double? Cutoff { get; init; }

    public double At { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(SoundFileJson))]
internal partial class SoundJsonContext : JsonSerializerContext;
