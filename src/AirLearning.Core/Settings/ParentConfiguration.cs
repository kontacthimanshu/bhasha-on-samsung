using AirLearning.Core.Primitives;
using AirLearning.Core.Privacy;
using AirLearning.Core.Session;

namespace AirLearning.Core.Settings;

/// <summary>
/// How the learner lifts and lowers the pen. <see cref="FingerFold"/> (default): index finger pointing up writes;
/// folding it down so the fingertip (red dot) sits inside the palm circle (yellow) lifts the pen.
/// </summary>
public enum PenMechanism { Pinch, Dwell, Remote, FingerFold }

public enum PreviewMode { Mirrored, NonMirrored, CanvasOnly, Split }

public enum TrailRenderer { CanvasView, Raster }

public enum CameraPath { Companion, Direct }

/// <summary>A paired companion: public identity only. The pairing secret lives in <see cref="ISecretStore"/>.</summary>
public sealed record PairedCompanion(string Fingerprint, string Name, string CompanionId, string Host, int Port);

/// <summary>
/// Parent settings (data-model.md §6, FR-079, T026). This is the only user data that is persisted.
/// It holds no child name, image, biometric data or secret.
/// </summary>
[DataLifetime(DataLifetime.PersistentSettings)]
public sealed record ParentConfiguration
{
    public string Language { get; init; } = "en";
    public LearningModeId Mode { get; init; } = LearningModeId.FreeWriting;
    public int Difficulty { get; init; } = 1;
    public CameraPath CameraPath { get; init; } = CameraPath.Companion;
    public string? CameraId { get; init; }
    public PenMechanism PenMechanism { get; init; } = PenMechanism.FingerFold;
    /// <summary>Settings saved before FingerFold existed have no such value: their Pinch default is upgraded once on load.</summary>
    public int PenRevision { get; init; } = CurrentPenRevision;
    public const int CurrentPenRevision = 1;
    /// <summary>OK must be held at least this long to put the pen down in Remote mode (150–600 ms).</summary>
    public int RemoteHoldMs { get; init; } = 250;
    public int DwellMs { get; init; } = 600;
    /// <summary>Calibrated writing region in NormalizedTracking space; null = not calibrated.</summary>
    public RectF? WritingRegion { get; init; }
    /// <summary>0..1, higher = easier to put the pen down.</summary>
    public double GestureSensitivity { get; init; } = 0.5;
    /// <summary>0..1, higher = more permissive recognition thresholds.</summary>
    public double RecognitionTolerance { get; init; } = 0.5;
    public double SpeechVolume { get; init; } = 0.8;
    public double SpeechRate { get; init; } = 1.0;
    public int SessionDurationMin { get; init; } = 20;
    public int CharacterCompletionMs { get; init; } = 1200;
    public int NumberCompletionMs { get; init; } = 1500;
    public bool ReducedMotion { get; init; }
    public bool HighContrast { get; init; }
    public bool TtsAllowed { get; init; } = true;
    public PreviewMode PreviewMode { get; init; } = PreviewMode.Mirrored;
    public bool BackgroundDimming { get; init; }
    /// <summary>Raster is the default: Tizen API 8 TVs have no VectorGraphics.CanvasView (research R8).</summary>
    public TrailRenderer TrailRenderer { get; init; } = TrailRenderer.Raster;
    public bool DiagnosticsOptIn { get; init; }
    public PairedCompanion? PairedCompanion { get; init; }

    /// <summary>Clamps every value into its documented range.</summary>
    public ParentConfiguration Normalized() => this with
    {
        Difficulty = Math.Clamp(Difficulty, 1, 5),
        RemoteHoldMs = Math.Clamp(RemoteHoldMs, 150, 600),
        DwellMs = Math.Clamp(DwellMs, 200, 3000),
        GestureSensitivity = Math.Clamp(GestureSensitivity, 0, 1),
        RecognitionTolerance = Math.Clamp(RecognitionTolerance, 0, 1),
        SpeechVolume = Math.Clamp(SpeechVolume, 0, 1),
        SpeechRate = Math.Clamp(SpeechRate, 0.5, 2.0),
        SessionDurationMin = Math.Clamp(SessionDurationMin, 1, 120),
        CharacterCompletionMs = Math.Clamp(CharacterCompletionMs, 400, 5000),
        NumberCompletionMs = Math.Clamp(NumberCompletionMs, 400, 5000),
    };
}
