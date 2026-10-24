namespace GhostEdit.App.Platform;

/// <summary>Retains one correction task so shutdown can cancel and await its cleanup asynchronously.</summary>
public sealed class ActiveCorrectionLifetime
{
    private readonly object _gate = new();
    private CancellationTokenSource? _cancellation;
    private Task? _task;

    public bool IsRunning
    {
        get { lock (_gate) return _task is { IsCompleted: false }; }
    }

    public Task Start(Func<CancellationToken, Task> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var cancellation = new CancellationTokenSource();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (_task is { IsCompleted: false })
                throw new InvalidOperationException("A correction request is already active.");
            _cancellation = cancellation;
            _task = completion.Task;
        }

        _ = RunAsync(operation, cancellation, completion);
        return completion.Task;
    }

    public void Cancel()
    {
        CancellationTokenSource? cancellation;
        Task? task;
        lock (_gate) { cancellation = _cancellation; task = _task; }
        if (task is not { IsCompleted: false }) return;
        try { cancellation?.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    public async Task CancelAndWaitAsync(TimeSpan timeout)
    {
        if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
        CancellationTokenSource? cancellation;
        Task? task;
        lock (_gate) { cancellation = _cancellation; task = _task; }
        if (task is null) return;
        if (!task.IsCompleted)
        {
            try { cancellation?.Cancel(); }
            catch (ObjectDisposedException) { }
        }
        try { await task.WaitAsync(timeout); }
        catch (OperationCanceledException) { }
    }

    private async Task RunAsync(Func<CancellationToken, Task> operation, CancellationTokenSource cancellation,
        TaskCompletionSource completion)
    {
        try
        {
            await operation(cancellation.Token).ConfigureAwait(false);
            completion.TrySetResult();
        }
        catch (OperationCanceledException ex)
        {
            completion.TrySetCanceled(ex.CancellationToken);
        }
        catch (Exception ex)
        {
            completion.TrySetException(ex);
        }
        finally
        {
            cancellation.Dispose();
            lock (_gate)
            {
                if (ReferenceEquals(_task, completion.Task))
                {
                    _task = null;
                    _cancellation = null;
                }
            }
        }
    }
}
