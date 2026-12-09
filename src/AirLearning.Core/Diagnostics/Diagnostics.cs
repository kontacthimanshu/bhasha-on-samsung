using AirLearning.Core.Privacy;

namespace AirLearning.Core.Diagnostics;

/// <summary>FR-097 diagnostic event catalogue. Events carry codes and numbers only, never coordinates or images.</summary>
public enum DiagnosticEventKind
{
    Initialized,
    CapabilityDetected,
    CaptureStarted,
    CaptureStopped,
    FramesDropped,
    TrackingLost,
    TrackingRecovered,
    RecognitionOutcome,
    SpeechStarted,
    SpeechEnded,
    SpeechError,
    AnimationStarted,
    AnimationEnded,
    ContentActivated,
    ContentValidationFailed,
    CompanionConnected,
    CompanionAuthFailed,
    CompanionDisconnected,
    SecretStoreBackend,
    Error,
}

/// <summary>
/// A privacy-safe event: <see cref="Code"/> is a short machine code (e.g. "Accepted", "score:0.8-0.9"),
/// <see cref="Value"/> an optional number (e.g. rendered object count). No coordinates, frames or text from children.
/// </summary>
public readonly record struct DiagnosticEvent(DiagnosticEventKind Kind, string? Code = null, double? Value = null);

public interface IDiagnosticsSink
{
    void Record(DiagnosticEvent e);
    void ObserveLatency(string stage, double milliseconds);
    void Increment(string counter, long by = 1);
    DiagnosticsSnapshot Snapshot();
}

/// <summary>Percentile summary over a bounded window of the most recent samples.</summary>
public sealed class LatencyHistogram
{
    private readonly double[] _samples;
    private int _count;
    private int _next;
    private readonly object _gate = new();

    public LatencyHistogram(int window = 4096) => _samples = new double[window];

    public void Add(double ms)
    {
        lock (_gate)
        {
            _samples[_next] = ms;
            _next = (_next + 1) % _samples.Length;
            if (_count < _samples.Length) _count++;
        }
    }

    public LatencySummary Summarize()
    {
        double[] copy;
        lock (_gate)
        {
            copy = new double[_count];
            Array.Copy(_samples, copy, _count);
        }
        if (copy.Length == 0) return new LatencySummary(0, 0, 0, 0, 0);
        Array.Sort(copy);
        double P(double q) => copy[Math.Min(copy.Length - 1, (int)Math.Ceiling(q * copy.Length) - 1)];
        return new LatencySummary(copy.Length, P(0.5), P(0.95), P(0.99), copy[copy.Length - 1]);
    }
}

public readonly record struct LatencySummary(int Count, double P50, double P95, double P99, double Max);

public sealed class Counter
{
    private long _value;
    public long Value => Interlocked.Read(ref _value);
    public void Add(long by = 1) => Interlocked.Add(ref _value, by);
}

/// <summary>Aggregate-only diagnostics (FR-089/097). Contains no coordinates, frames or images.</summary>
[DataLifetime(DataLifetime.Session)]
public sealed record DiagnosticsSnapshot(
    IReadOnlyDictionary<string, LatencySummary> Latencies,
    IReadOnlyDictionary<string, long> Counters,
    IReadOnlyDictionary<DiagnosticEventKind, long> EventCounts,
    IReadOnlyList<DiagnosticEvent> RecentEvents,
    long ManagedMemoryBytes);

/// <summary>In-memory aggregate diagnostics sink.</summary>
public sealed class InMemoryDiagnostics : IDiagnosticsSink
{
    private readonly Dictionary<string, LatencyHistogram> _latency = new();
    private readonly Dictionary<string, Counter> _counters = new();
    private readonly Dictionary<DiagnosticEventKind, long> _events = new();
    private readonly Queue<DiagnosticEvent> _recent = new();
    private readonly object _gate = new();
    private const int RecentLimit = 64;

    public void Record(DiagnosticEvent e)
    {
        lock (_gate)
        {
            _events[e.Kind] = _events.TryGetValue(e.Kind, out var n) ? n + 1 : 1;
            _recent.Enqueue(e);
            while (_recent.Count > RecentLimit) _recent.Dequeue();
        }
    }

    public void ObserveLatency(string stage, double milliseconds)
    {
        LatencyHistogram h;
        lock (_gate)
        {
            if (!_latency.TryGetValue(stage, out h!)) _latency[stage] = h = new LatencyHistogram();
        }
        h.Add(milliseconds);
    }

    public void Increment(string counter, long by = 1)
    {
        Counter c;
        lock (_gate)
        {
            if (!_counters.TryGetValue(counter, out c!)) _counters[counter] = c = new Counter();
        }
        c.Add(by);
    }

    public DiagnosticsSnapshot Snapshot()
    {
        lock (_gate)
        {
            return new DiagnosticsSnapshot(
                _latency.ToDictionary(kv => kv.Key, kv => kv.Value.Summarize()),
                _counters.ToDictionary(kv => kv.Key, kv => kv.Value.Value),
                new Dictionary<DiagnosticEventKind, long>(_events),
                _recent.ToList(),
                GC.GetTotalMemory(false));
        }
    }
}
