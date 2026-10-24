namespace GhostEdit.Core.Corrections;

/// <summary>Rejects results from any correction request invalidated by cancellation or replacement.</summary>
public sealed class RequestGeneration
{
    private long _current;

    public long Begin() => Interlocked.Increment(ref _current);

    public void Invalidate() => Interlocked.Increment(ref _current);

    public bool IsCurrent(long generation) => Volatile.Read(ref _current) == generation;
}
