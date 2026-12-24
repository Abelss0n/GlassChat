namespace GlassChat.Util;

// Owned by one plugin lifetime. Jobs must not wait for another framework tick
// during unload. Pass the token through any scheduled framework callbacks.
internal sealed class BackgroundWork : IDisposable
{
    private readonly CancellationTokenSource Stop = new();
    private readonly HashSet<Task> Jobs = [];
    private bool Closed;
    public CancellationToken Token { get; }

    public BackgroundWork()
    {
        Token = Stop.Token;
    }

    public void Run(Action<CancellationToken> action) => Run(token =>
    {
        action(token);
        return Task.CompletedTask;
    });

    public void Run(Func<CancellationToken, Task> action)
    {
        lock (Jobs)
        {
            if (Closed)
                return;

            var token = Token;
            var job = Task.Run(async () =>
            {
                try { await action(token).ConfigureAwait(false); }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { }
                catch (Exception ex) { Plugin.Log.Error(ex, "GlassChat background operation failed"); }
            }, token);
            Jobs.Add(job);
            _ = job.ContinueWith(completed =>
            {
                lock (Jobs)
                    Jobs.Remove(completed);
            }, TaskScheduler.Default);
        }
    }

    public void Dispose()
    {
        Task[] pending;
        lock (Jobs)
        {
            if (Closed)
                return;
            Closed = true;
            pending = Jobs.ToArray();
        }

        Stop.Cancel();
        Task.WhenAll(pending).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing).GetAwaiter().GetResult();
        Stop.Dispose();
    }
}
