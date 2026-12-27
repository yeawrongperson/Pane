namespace Wallflow.Core;

/// <summary>
/// Limits the pixel memory that all renders use together. A desktop render goes ahead of waiting previews.
/// Waiting blocks the calling worker thread, so callers must bound how many can wait.
/// </summary>
public sealed class ImageMemoryBudget(long capacity)
{
    private readonly object _gate = new();
    private long _used;
    private int _desktopWaiting;

    public long Capacity => capacity;
    public long Used { get { lock (_gate) return _used; } }

    public IDisposable Reserve(long bytes, bool preview, CancellationToken token)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bytes, capacity);
        lock (_gate)
        {
            if (!preview) _desktopWaiting++;
            try
            {
                while (_used + bytes > capacity || preview && _desktopWaiting > 0)
                {
                    token.ThrowIfCancellationRequested();
                    Monitor.Wait(_gate, 50);
                }
                _used += bytes;
            }
            finally
            {
                if (!preview) _desktopWaiting--;
                Monitor.PulseAll(_gate);
            }
        }
        return new Reservation(this, bytes);
    }

    private sealed class Reservation(ImageMemoryBudget owner, long bytes) : IDisposable
    {
        private int _released;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) != 0) return;
            lock (owner._gate) { owner._used -= bytes; Monitor.PulseAll(owner._gate); }
        }
    }
}
