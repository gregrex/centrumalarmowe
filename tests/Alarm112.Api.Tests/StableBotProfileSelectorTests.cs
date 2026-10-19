using Alarm112.Application.Services;

namespace Alarm112.Api.Tests;

public sealed class StableBotProfileSelectorTests
{
    [Theory]
    [InlineData("session-a", 3, 0)]
    [InlineData("session-c", 3, 2)]
    [InlineData("demo-0123456789abcdef0123456789abcdef", 3, 1)]
    public void GetIndex_IsStableForKnownSessionIds(string sessionId, int profileCount, int expectedIndex)
    {
        Assert.Equal(expectedIndex, StableBotProfileSelector.GetIndex(sessionId, profileCount));
    }

    [Fact]
    public void GetIndex_RejectsEmptyProfileSet()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => StableBotProfileSelector.GetIndex("session-a", 0));
    }
}
