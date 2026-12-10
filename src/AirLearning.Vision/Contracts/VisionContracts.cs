using AirLearning.Capture.Contracts;
using AirLearning.Core.Primitives;
using AirLearning.Core.Privacy;

namespace AirLearning.Vision.Contracts;

public enum TensorElementType { Float32, UInt8 }

public sealed record TensorSpec(string Name, int[] Shape, TensorElementType ElementType)
{
    public int ElementCount => Shape.Aggregate(1, (a, b) => a * b);
}

/// <summary>A model file plus the identity and tensor contract it must satisfy (refused otherwise).</summary>
public sealed record ModelDescriptor(string Name, string Path, string Sha256, IReadOnlyList<TensorSpec> Inputs, IReadOnlyList<TensorSpec> Outputs);

/// <summary>Caller-owned input buffer (no per-call allocation).</summary>
public readonly record struct TensorInput(string Name, ReadOnlyMemory<float> Data);

/// <summary>Caller-owned output buffer that the runtime fills.</summary>
public readonly record struct TensorOutput(string Name, Memory<float> Data);

public interface IInferenceRuntime : IDisposable
{
    /// <summary>"tizen-ml-singleshot", "onnxruntime-cpu".</summary>
    string RuntimeId { get; }
    /// <summary>Loads a model. Throws <see cref="ModelVerificationException"/> on hash or tensor-spec mismatch.</summary>
    IInferenceModel Load(ModelDescriptor model);
}

public interface IInferenceModel : IDisposable
{
    ModelDescriptor Descriptor { get; }
    void Run(ReadOnlySpan<TensorInput> inputs, Span<TensorOutput> outputs);
}

public sealed class ModelVerificationException : Exception
{
    public ModelVerificationException(string message) : base(message) { }
}

public enum Handedness { Left, Right, Unknown }

/// <summary>21 hand landmarks of one hand in one frame (MediaPipe topology; 8 = index fingertip).</summary>
[DataLifetime(DataLifetime.TransientFrame)]
public sealed record HandObservation(
    long FrameSequence,
    MonotonicTimestamp Timestamp,
    IReadOnlyList<Point3> Landmarks,
    Handedness Handedness,
    double HandednessConfidence,
    double DetectionConfidence,
    int TrackId)
{
    public const int Wrist = 0, ThumbTip = 4, IndexMcp = 5, IndexTip = 8, MiddleMcp = 9, PinkyMcp = 17;

    public Point2 IndexFingertip => Landmarks[IndexTip].XY;

    /// <summary>Hand scale: wrist → middle-finger MCP distance in normalized units (used to normalize gestures).</summary>
    public double Scale => Landmarks[Wrist].XY.DistanceTo(Landmarks[MiddleMcp].XY);

    public Point2 Center
    {
        get
        {
            double x = 0, y = 0;
            foreach (var p in Landmarks) { x += p.X; y += p.Y; }
            return new Point2(x / Landmarks.Count, y / Landmarks.Count);
        }
    }
}

[DataLifetime(DataLifetime.TransientFrame)]
public sealed record HandTrackingResult(long FrameSequence, MonotonicTimestamp Timestamp, IReadOnlyList<HandObservation> Hands)
{
    public static HandTrackingResult Empty(long seq, MonotonicTimestamp ts) => new(seq, ts, Array.Empty<HandObservation>());
}

public interface IHandTracker
{
    /// <summary>0..n hands with session-local track ids (never biometric identities).</summary>
    HandTrackingResult Process(CapturedFrame frame);
}

public enum PenState { Unknown, Up, Down }

public enum PenSource { Pinch, Dwell, Remote, FingerFold }

public readonly record struct PenSignal(PenState State, PenSource Source);

/// <summary>Remote-control key state relevant to writing.</summary>
public readonly record struct RemoteKeyState(bool OkHeld, TimeSpan OkPressedAt);

public interface IPenStateSource
{
    PenSource Source { get; }
    PenSignal Evaluate(HandObservation? hand, RemoteKeyState keys, TimeSpan now);
    void Reset();
}

/// <summary>The active learner's index fingertip in one frame (NormalizedTracking space).</summary>
[DataLifetime(DataLifetime.TransientAttempt)]
public sealed record FingertipObservation(long FrameSequence, MonotonicTimestamp Timestamp, Point2 Position, double Confidence, int TrackId, PenSignal Pen);
