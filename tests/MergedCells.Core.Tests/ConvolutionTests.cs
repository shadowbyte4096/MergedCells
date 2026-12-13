using AutoFixture;
using MergedCells.Curation;

namespace MergedCells.Core.Tests;

public class ConvolutionTests
{
    private static double[] Values(int count)
    {
        var random = new GameRandom(new Fixture().Create<ulong>());
        return Enumerable.Range(0, count).Select(_ => random.Next(-1000, 1001) / 1000.0).ToArray();
    }

    [Fact]
    public void Convolution_matches_adding_each_echo_up()
    {
        var sound = Values(300);
        var room = Values(70);
        var expected = new double[369];
        for (var i = 0; i < sound.Length; i++)
        {
            for (var j = 0; j < room.Length; j++)
            {
                expected[i + j] += sound[i] * room[j];
            }
        }

        var actual = Convolution.Of(sound, room);

        Assert.Equal(expected.Length, actual.Length);
        Assert.All(actual.Zip(expected), pair => Assert.Equal(pair.Second, pair.First, 1e-9));
    }
}
