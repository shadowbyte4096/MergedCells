namespace MergedCells.Core.Tests;

public class IvyLeafTests
{
    [Fact]
    public void The_middle_is_inside()
    {
        Assert.True(IvyLeaf.Distance(0.5f, 0.5f) < 0);
    }

    [Theory]
    [InlineData(0.02f, 0.05f)]
    [InlineData(0.02f, 0.95f)]
    [InlineData(1.0f, 0.5f)]
    [InlineData(0.9f, 0.1f)]
    public void Points_off_the_leaf_are_outside(float x, float y)
    {
        Assert.True(IvyLeaf.Distance(x, y) > 0);
    }

    [Theory]
    [InlineData(0.3f, 0.2f)]
    [InlineData(0.7f, 0.35f)]
    [InlineData(0.15f, 0.45f)]
    public void The_leaf_is_symmetric_about_its_midrib(float x, float offset)
    {
        Assert.Equal(IvyLeaf.Distance(x, 0.5f - offset), IvyLeaf.Distance(x, 0.5f + offset), 5);
    }

    [Fact]
    public void The_leaf_reaches_its_base()
    {
        Assert.True(IvyLeaf.Distance(0.02f, 0.5f) < 0);
    }
}
