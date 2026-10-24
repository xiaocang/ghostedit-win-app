namespace GhostEdit.App.Platform;

/// <summary>Tracks cancellable async operations so application shutdown can await their cleanup.</summary>
public sealed class ApplicationOperationRegistry
{
    private readonly object _gate = new();
    private readonly HashSet<OperationLease> _operations = [];

    public int PendingCount { get { lock (_gate) return _operations.Count; } }

    public OperationLease Track(CancellationTokenSource cancellation)
    {
        ArgumentNullException.ThrowIfNull(cancellation);
        var lease = new OperationLease(this, cancellation);
        lock (_gate) _operations.Add(lease);
        return lease;
    }

    public void CancelAll()
    {
        OperationLease[] snapshot;
        lock (_gate) snapshot = _operations.ToArray();
        foreach (var operation in snapshot) operation.Cancel();
    }

    public async Task CancelAndWaitAsync(TimeSpan timeout)
    {
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        OperationLease[] snapshot;
        lock (_gate) snapshot = _operations.ToArray();
        foreach (var operation in snapshot) operation.Cancel();
        if (snapshot.Length == 0) return;
        await Task.WhenAll(snapshot.Select(operation => operation.Completion)).WaitAsync(timeout);
    }

    private void Remove(OperationLease lease)
    {
        lock (_gate) _operations.Remove(lease);
    }

    public sealed class OperationLease : IDisposable
    {
        private readonly ApplicationOperationRegistry _owner;
        private readonly CancellationTokenSource _cancellation;
        private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _disposed;

        internal OperationLease(ApplicationOperationRegistry owner, CancellationTokenSource cancellation)
        {
            _owner = owner;
            _cancellation = cancellation;
        }

        internal Task Completion => _completion.Task;

        internal void Cancel()
        {
            try { _cancellation.Cancel(); }
            catch (ObjectDisposedException) { }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _owner.Remove(this);
            _completion.TrySetResult();
        }
    }
}
