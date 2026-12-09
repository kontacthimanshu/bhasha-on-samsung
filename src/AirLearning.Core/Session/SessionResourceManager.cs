using AirLearning.Core.Privacy;

namespace AirLearning.Core.Session;

/// <summary>
/// Releases transient data on time, according to its <see cref="DataLifetime"/> (T168, FR-087).
/// Components register a release action for each resource they hold: frame buffers, the FramePump,
/// attempt strokes and canvases, session caches. The manager then runs those actions:
/// - at the end of an attempt: TransientAttempt;
/// - when the camera stops: TransientFrame (drains the pump and returns pooled buffers);
/// - when the session ends: everything except PersistentSettings and Package data.
/// Release actions run once each, in reverse registration order. A failing action never stops the
/// others from running.
/// </summary>
public sealed class SessionResourceManager
{
    private readonly object _gate = new();
    private readonly List<(DataLifetime Lifetime, string Name, Action Release)> _held = new();

    public event EventHandler<(DataLifetime Lifetime, string Name)>? Released;
    public event EventHandler<(string Name, Exception Error)>? ReleaseFailed;

    /// <summary>Registers a resource. Dispose the returned handle to unregister it without releasing.</summary>
    public IDisposable Register(DataLifetime lifetime, string name, Action release)
    {
        if (lifetime is DataLifetime.PersistentSettings or DataLifetime.Package)
            throw new ArgumentException("Persistent settings and packaged content are not session resources.", nameof(lifetime));
        var entry = (lifetime, name, release);
        lock (_gate) _held.Add(entry);
        return new Handle(() => { lock (_gate) _held.Remove(entry); });
    }

    public int Count(DataLifetime lifetime) { lock (_gate) return _held.Count(h => h.Lifetime == lifetime); }
    public int Total { get { lock (_gate) return _held.Count; } }

    public void OnAttemptEnded() => ReleaseWhere(l => l == DataLifetime.TransientAttempt);
    public void OnCaptureStopped() => ReleaseWhere(l => l == DataLifetime.TransientFrame);
    public void OnSessionEnded() => ReleaseWhere(_ => true);

    private void ReleaseWhere(Func<DataLifetime, bool> match)
    {
        List<(DataLifetime Lifetime, string Name, Action Release)> due;
        lock (_gate)
        {
            due = _held.Where(h => match(h.Lifetime)).ToList();
            _held.RemoveAll(h => match(h.Lifetime));
        }
        for (var i = due.Count - 1; i >= 0; i--)
        {
            try
            {
                due[i].Release();
                Released?.Invoke(this, (due[i].Lifetime, due[i].Name));
            }
            catch (Exception e) { ReleaseFailed?.Invoke(this, (due[i].Name, e)); }
        }
    }

    private sealed class Handle : IDisposable
    {
        private Action? _dispose;
        public Handle(Action dispose) => _dispose = dispose;
        public void Dispose() => Interlocked.Exchange(ref _dispose, null)?.Invoke();
    }
}
