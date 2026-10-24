using GhostEdit.Core.Corrections;

namespace GhostEdit.Core.Tests;

public sealed class RequestGenerationTests
{
    [Fact]
    public void InvalidateAndReplacement_MakeOlderRequestStale()
    {
        var guard = new RequestGeneration();
        var first = guard.Begin();
        Assert.True(guard.IsCurrent(first));

        guard.Invalidate();
        Assert.False(guard.IsCurrent(first));

        var second = guard.Begin();
        Assert.True(guard.IsCurrent(second));
        Assert.False(guard.IsCurrent(first));
    }
}
