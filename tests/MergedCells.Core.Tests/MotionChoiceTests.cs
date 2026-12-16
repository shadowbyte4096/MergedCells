using MergedCells.Core;

namespace MergedCells.Core.Tests;

public class MotionChoiceTests
{
    [Theory]
    [InlineData(null, false, false)]
    [InlineData(null, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void Reduced_follows_the_saved_choice_else_the_phone(bool? saved, bool phone, bool expected)
    {
        Assert.Equal(expected, MotionChoice.Reduced(saved, phone));
    }
}
