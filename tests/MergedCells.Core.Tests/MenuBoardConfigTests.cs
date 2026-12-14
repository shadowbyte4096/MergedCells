namespace MergedCells.Core.Tests;

public class MenuBoardConfigTests
{
    private static MenuBoardConfig Changed(string key, double value)
    {
        var config = MenuBoardConfigs.With();
        return key switch
        {
            "strengthPercent" => config with { StrengthPercent = (int)value },
            "squareSize" => config with { SquareSize = value },
            "driftSquaresPerSecond" => config with { DriftSquaresPerSecond = value },
            "slowestPercent" => config with { SlowestPercent = (int)value },
            "fastestPercent" => config with { FastestPercent = (int)value },
            "easeSeconds" => config with { EaseSeconds = value },
            "reachRows" => config with { ReachRows = (int)value },
            "pauseSeconds" => config with { PauseSeconds = value },
            "endSeconds" => config with { EndSeconds = value },
            "fadeSeconds" => config with { FadeSeconds = value },
            "travelRows" => config with { TravelRows = (int)value },
            "maxStripSquares" => config with { MaxStripSquares = (int)value },
            "minMoves" => config with { MinMoves = (int)value },
            "maxClimbRows" => config with { MaxClimbRows = (int)value },
            "maxDropRows" => config with { MaxDropRows = (int)value },
            "wallPercent" => config with { WallPercent = (int)value },
            "trapPercent" => config with { TrapPercent = (int)value },
            "teleporterPercent" => config with { TeleporterPercent = (int)value },
            "maxTries" => config with { MaxTries = (int)value },
            _ => throw new ArgumentOutOfRangeException(nameof(key), key, "No such number."),
        };
    }

    [Theory]
    [InlineData("strengthPercent", -1)]
    [InlineData("strengthPercent", 101)]
    [InlineData("squareSize", 39.9)]
    [InlineData("squareSize", 200.1)]
    [InlineData("squareSize", double.NaN)]
    [InlineData("driftSquaresPerSecond", 0)]
    [InlineData("driftSquaresPerSecond", 10.1)]
    [InlineData("driftSquaresPerSecond", double.NaN)]
    [InlineData("slowestPercent", 0)]
    [InlineData("slowestPercent", 101)]
    [InlineData("fastestPercent", 99)]
    [InlineData("fastestPercent", 501)]
    [InlineData("easeSeconds", 0)]
    [InlineData("easeSeconds", 10.1)]
    [InlineData("easeSeconds", double.NaN)]
    [InlineData("reachRows", 0)]
    [InlineData("reachRows", 11)]
    [InlineData("pauseSeconds", 0)]
    [InlineData("pauseSeconds", 10.1)]
    [InlineData("pauseSeconds", double.NaN)]
    [InlineData("endSeconds", 0)]
    [InlineData("endSeconds", 10.1)]
    [InlineData("endSeconds", double.NaN)]
    [InlineData("fadeSeconds", 0)]
    [InlineData("fadeSeconds", 10.1)]
    [InlineData("fadeSeconds", double.NaN)]
    [InlineData("travelRows", 9)]
    [InlineData("travelRows", 101)]
    [InlineData("maxStripSquares", 1)]
    [InlineData("maxStripSquares", 21)]
    [InlineData("minMoves", 0)]
    [InlineData("minMoves", 101)]
    [InlineData("maxClimbRows", -1)]
    [InlineData("maxClimbRows", 11)]
    [InlineData("maxDropRows", 0)]
    [InlineData("maxDropRows", 21)]
    [InlineData("wallPercent", -1)]
    [InlineData("wallPercent", 31)]
    [InlineData("trapPercent", -1)]
    [InlineData("trapPercent", 31)]
    [InlineData("teleporterPercent", -1)]
    [InlineData("teleporterPercent", 31)]
    [InlineData("maxTries", 0)]
    [InlineData("maxTries", 100_001)]
    public void Menu_board_config_out_of_range_is_refused(string key, double value)
    {
        Assert.Equal("menuBoard." + key, Assert.Throws<ArgumentOutOfRangeException>(Changed(key, value).CheckRanges).ParamName);
    }

    [Theory]
    [InlineData("strengthPercent", 0)]
    [InlineData("strengthPercent", 100)]
    [InlineData("squareSize", 40)]
    [InlineData("squareSize", 200)]
    [InlineData("driftSquaresPerSecond", 10)]
    [InlineData("slowestPercent", 1)]
    [InlineData("slowestPercent", 100)]
    [InlineData("fastestPercent", 100)]
    [InlineData("fastestPercent", 500)]
    [InlineData("easeSeconds", 10)]
    [InlineData("reachRows", 1)]
    [InlineData("reachRows", 10)]
    [InlineData("pauseSeconds", 10)]
    [InlineData("endSeconds", 10)]
    [InlineData("fadeSeconds", 10)]
    [InlineData("travelRows", 10)]
    [InlineData("travelRows", 100)]
    [InlineData("maxStripSquares", 2)]
    [InlineData("maxStripSquares", 20)]
    [InlineData("minMoves", 1)]
    [InlineData("minMoves", 100)]
    [InlineData("maxClimbRows", 0)]
    [InlineData("maxClimbRows", 10)]
    [InlineData("maxDropRows", 1)]
    [InlineData("maxDropRows", 20)]
    [InlineData("wallPercent", 0)]
    [InlineData("wallPercent", 30)]
    [InlineData("trapPercent", 0)]
    [InlineData("trapPercent", 30)]
    [InlineData("teleporterPercent", 0)]
    [InlineData("teleporterPercent", 30)]
    [InlineData("maxTries", 1)]
    [InlineData("maxTries", 100_000)]
    public void Menu_board_config_at_its_limits_passes(string key, double value)
    {
        Changed(key, value).CheckRanges();
    }
}
